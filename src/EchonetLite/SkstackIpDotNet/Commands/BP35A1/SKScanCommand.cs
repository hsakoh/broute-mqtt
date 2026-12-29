using SkstackIpDotNet.Events;
using SkstackIpDotNet.Responses;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace SkstackIpDotNet.Commands.BP35A1
{

    /// <summary>
    /// 指定したチャンネルに対してアクティブスキャンまたは ED スキャンを実行します。
    /// アクティブスキャンは、PAN を発見する度に EPANDESC イベントが発生して内容が通知されます。その後、指定したすべてのチャンネルのスキャンが完了すると EVENT イベントが 0x1Eコードで発生して終了を通知します。
    /// ED スキャンは、スキャンが完了した時点で EEDSCAN イベントが発生します。
    /// Pairing 値(8 バイト)は S0A で設定します。
    /// Pairing ID が付与された拡張ビーコン要求を受信したコーディネータは、同じ Pairing 値が設定されている場合に、拡張ビーコンを応答します。
    /// MODE に 3 を指定すると、拡張ビーコン要求に Information Element を含めません。コーディネータは拡張ビーコンを応答します
    /// </summary>
    /// <remarks>
    /// コンストラクタ
    /// </remarks>
    /// <param name="input"></param>
    internal class SKScanCommand(SKScanCommand.Input input) : AbstractSKCommand<SKScanCommand.SKScanResponse>("SKSCAN")
    {
        bool isResponseCommandEndReceived = false;
        bool isEEDSCANReceiveStart = false;
        List<string> eventBufferEPANDESC = null;
        bool isEPANDESCReceiveStart = false;
        readonly SKScanResponse response = new();
        public override void ReceiveHandler(object sendor, string eventRow)
        {
            base.ReceiveHandler(sendor, eventRow);
            if (eventRow.StartsWith("OK"))
            {
                isResponseCommandEndReceived = true;
            }
            else if (eventRow.StartsWith("FAIL"))
            {
                throw new Exception($"Command Fail {eventRow}");
            }
            else if (eventRow.StartsWith("EVENT"))
            {
                var receivedEvent = new EVENT(eventRow, false);
                //完了通知は、EDスキャンが0x1F、アクティブスキャンが0x22
                //0x20(ビーコン受信)など、スキャンの途中に届くほかのイベントでは終わらせない
                if (receivedEvent.Num == (Arg.ScanMode == ScanMode.EdScan ? "1F" : "22"))
                {
                    response.@event = receivedEvent;
                    //EVENTより後にEEDSCANが来るので、0.5秒後に終わらせる
                    Task.Delay(500).ContinueWith((t) =>
                    {
                        if (isResponseCommandEndReceived)
                        {
                            TaskCompletionSource.TrySetResult(response);
                        }
                    });
                }
            }
            else if (eventRow.StartsWith("EEDSCAN"))
            {
                isEEDSCANReceiveStart = true;
            }
            else if (isEEDSCANReceiveStart)
            {
                response.eedscan = new EEDSCAN(eventRow, false);
                isEEDSCANReceiveStart = false;
            }
            else if (eventRow.StartsWith("EPANDESC"))
            {
                isEPANDESCReceiveStart = true;
                eventBufferEPANDESC =
                [
                    eventRow
                ];
            }
            else if (isEPANDESCReceiveStart)
            {
                eventBufferEPANDESC.Add(eventRow);
                if (eventBufferEPANDESC.Count == 7 && Arg.ScanMode == ScanMode.ActiveScanWithIE)
                {
                    response.epandescs.Add(new EPANDESC(string.Join("\r\n", eventBufferEPANDESC), false));
                    eventBufferEPANDESC.Clear();
                    isEPANDESCReceiveStart = false;
                }
                if (eventBufferEPANDESC.Count == 6 && Arg.ScanMode == ScanMode.ActiveScanWithoutIE)
                {
                    response.epandescs.Add(new EPANDESC(string.Join("\r\n", eventBufferEPANDESC), false));
                    eventBufferEPANDESC.Clear();
                    isEPANDESCReceiveStart = false;
                }
            }
        }
        public class Input
        {

            /// <summary>
            /// 0:ED スキャン
            /// 2:アクティブスキャン（IE あり）
            /// 3:アクティブスキャン（IE なし）
            /// </summary>
            public ScanMode ScanMode { get; set; }
            /// <summary>
            /// スキャンするチャンネルをビットマップフラグで指定します。
            /// 最下位ビットがチャンネル 33 に対応します。
            /// </summary>
            public uint ChannelMask { get; set; }
            /// <summary>
            /// 各チャンネルのスキャン時間を指定します。
            /// スキャン時間は以下の式で計算されます。
            /// 0.01 sec * (2^DURATION + 1)
            /// 値域：0-14
            /// </summary>
            public byte Duration { get; set; }
            /// <summary>
            /// 完了待ちタイムアウト(ミリ秒)を明示する場合に指定します。
            /// 未指定または 0 以下の場合は、ChannelMask と Duration から計算します。
            /// </summary>
            public int? TimeoutMilliseconds { get; set; }
        }
        private Input Arg { get; set; } = input;


        internal override byte[] Arguments
        {
            get { return Encoding.ASCII.GetBytes($"{(char)Arg.ScanMode} {BytesConvert.ToHexString(BitConverter.GetBytes(Arg.ChannelMask))} {Arg.Duration}"); }
        }
        /// <summary>
        /// 実際にスキャンされるチャンネル(33～60の28チャンネル)のマスク
        /// </summary>
        private const uint ScannableChannelMask = 0x0FFFFFFF;

        //計算上のスキャン時間より完了が遅い機器があるため、2倍に見積もったうえで3秒の余裕を加える
        internal override int Timeout => Arg.TimeoutMilliseconds is int timeout and > 0
            ? timeout
            : (int)(Math.Pow(2, Arg.Duration) + 1) * 10 * Math.Max(1, BitOperations.PopCount(Arg.ChannelMask & ScannableChannelMask)) * 2 + 3000;

        public class SKScanResponse
        {
            public List<EPANDESC> epandescs = [];
            public EEDSCAN eedscan = null;
            public EVENT @event = null;
        }
    }
}
