/*
    Motorola MC14500B Industrial Control Unit, AKA "1-Bit CPU"

    Description from the "official" datasheet:
        The MC14500B Industrial Control Unit (ICU) is a single–bit CMOS
        processor. The ICU is designed for use in systems requiring decisions based
        on successive single–bit information. An external ROM stores the control
        program. With a program counter (and output latches and input multiplexers,
        if required) the ICU in a system forms a stored–program controller that
        replaces combinatorial logic. Applications include relay logic processing,
        serial data manipulation and control. The ICU also may control an MPU or be
        controlled by an MPU.

    https://en.wikipedia.org/wiki/Motorola_MC14500
*/

/* Pin indexes
    I - Input
    O - Output

    I0 - RST
    I1 - DATA IN
    I2 - I3
    I3 - I2
    I4 - I1
    I5 - I0
    I6 - X2
    
    O0 - WRITE
    O1 - DATA OUT
    O2 - RR
    O3 - JMP
    O4 - RTN
    O5 - FLAG O
    O6 - FLAG F
    O7 - X1
    
    These should never be used.
    I98 - Vss
    I99 - Vdd
*/

using LogicAPI.Server.Components;
using System.Diagnostics.Tracing;

namespace FoxFireFive.FoxsCPUs.Server
{
    public class MC14500B : LogicComponent
    {
        private byte inst = 0; // Instruction
        private bool ien = false; // Input Enable
        private bool oen = false; // Output Enable
        private bool rr = false; // Result Register

        private bool skip = false; // Skip next instruction

        private bool edge = false; // Clock edge

        private IInputPeg clk = null; // Clock, X2
        private IInputPeg rst = null; // Reset
        private IInputPeg dataIn = null; // Data Input

        private IInputPeg i0 = null; // Instruction bit 0
        private IInputPeg i1 = null; // Instruction bit 1
        private IInputPeg i2 = null; // Instruction bit 2
        private IInputPeg i3 = null; // Instruction bit 3

        private IOutputPeg x1 = null; // Clock output
        private IOutputPeg rrOut = null; // Result Register Output
        private IOutputPeg jmp = null; // Jump flag
        private IOutputPeg rtn = null; // Return flag
        private IOutputPeg flagO = null; // NOPO flag
        private IOutputPeg flagF = null; // NOPF flag
        private IOutputPeg dataOut = null; // Data Output
        private IOutputPeg write = null; // Write signal

        public override bool InputAtIndexShouldTriggerComponentLogicUpdates(int inputIndex)
        {
            return inputIndex switch
            {
                0 => true,
                6 => true,
                _ => false,
            };
        }

        protected override void Initialize()
        {
            rst = Inputs[0];
            dataIn = Inputs[1];
            i3 = Inputs[2];
            i2 = Inputs[3];
            i1 = Inputs[4];
            i0 = Inputs[5];
            clk = Inputs[6];

            write = Outputs[0];
            dataOut = Outputs[1];
            rrOut = Outputs[2];
            jmp = Outputs[3];
            rtn = Outputs[4];
            flagO = Outputs[5];
            flagF = Outputs[6];
            x1 = Outputs[7];
        }

        protected override void DoLogicUpdate()
        {
            if (rst.On)
            {
                Reset();
                return;
            }

            x1.On = !clk.On;

            if (clk.On)
            {
                edge = true;
                dataOut.On = false;

                if (skip)
                {
                    SetFlags(false, false, false, false);
                    skip = false;
                    return;
                }

                inst = (byte)((i0.On ? 1 : 0) | (i1.On ? 2 : 0) | (i2.On ? 4 : 0) | (i3.On ? 8 : 0));

                SetFlags();
                Execute();
            } 
            else
            {
                if (edge)
                {
                    rrOut.On = rr;
                    write.On = false;
                    edge = false;
                }
            }
        }

        private void Reset()
        {
            x1.On = true;
            rrOut.On = false;
            jmp.On = false;
            rtn.On = false;
            flagO.On = false;
            flagF.On = false;
            dataOut.On = false;
            write.On = false;

            oen = false;
            ien = false;
            rr = false;
        }

        private void SetFlags(bool j = false, bool r = false, bool o = false, bool f = false)
        {
            jmp.On = j;
            rtn.On = r;
            flagO.On = o;
            flagF.On = f;
        }

        private void Execute()
        {
            switch (inst)
            {
                case 0: // NOPO
                    SetFlags(false, false, true);
                    break;

                case 1: // LD
                    if (ien) rr = dataIn.On;
                    else rr = false;
                    break;

                case 2: // LDC
                    if (ien) rr = !dataIn.On;
                    else rr = true;
                    break;

                case 3: // AND
                    if (ien) rr = rr && dataIn.On;
                    else rr = false;
                    break;

                case 4: // ANDC
                    if (ien) rr = rr && !dataIn.On;
                    break;

                case 5: // OR
                    if (ien) rr = rr || dataIn.On;
                    break;

                case 6: // ORC
                    if (ien) rr = rr || !dataIn.On;
                    else rr = true;
                    break;

                case 7: // XNOR
                    if (ien) rr = rr == dataIn.On;
                    else rr = !rr;
                    break;

                case 8: // STO
                    if (!oen) break;
                    write.On = true;
                    dataOut.On = rr;
                    break;

                case 9: // STOC
                    if (!oen) break;
                    write.On = true;
                    dataOut.On = !rr;
                    break;

                case 0xA: // IEN
                    ien = dataIn.On;
                    break;

                case 0xB: // OEN
                    oen = dataIn.On;
                    break;

                case 0xC: // JMP
                    SetFlags(true);
                    break;

                case 0xD: // RTN
                    SetFlags(false, true);
                    skip = true;
                    break;

                case 0xE: // SKZ
                    if (!rr) skip = true;
                    break;

                case 0xF: // NOPF
                    SetFlags(false, false, false, true);
                    break;

                default:
                    Logger.Warn("This should never happen");
                    break;
            }
        }
    }
}
