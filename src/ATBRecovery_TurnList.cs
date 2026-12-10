
namespace Fahrenheit.Modules.FFX2TurnBased;

public unsafe partial class ATBRecoveryModule : FhModule
{

    // TURN ORDER WINDOW STUFF ----------------------------------------------------------------------------

    const int CHR_STRIDE = 0x17E0;
    const int ATB_REMAIN_OFFSET = 0x9D8;
    const int ATB_LENGTH_OFFSET = 0x9DC;

    const uint TURNS_TO_SHOW = 16;

    int ReadATBValue(uint chr_id)
    {
        Chr* chr = FFX2.FhCall.MsGetChr.fnptr!(chr_id);
        int chr_base_addr = (int)chr;
        int atb_remaining = *(int*)(chr_base_addr + ATB_REMAIN_OFFSET);

        return atb_remaining;
    }

    public struct SimTurnEntry
    {
        public uint chr_id;
        public int time; // at what point of simulation is the turn
        public string chr_name;
        public bool is_Targeted;

        public SimTurnEntry(uint chrId, int simTime, string chrName, bool isTargeted)
        {
            chr_id = chrId;
            time = simTime;
            chr_name = chrName;
            is_Targeted = isTargeted;
        }
    }

    class SimBattleUnit
    {
        public int chr_id;
        public ushort mon_id;              // is 0 for player characters, is 0x1xxx for enemies
        public int base_addr;
        public string chr_name;
        public int atb_remaining;          // current time_remaining
        public bool hasHpRemaining;
        public bool isActualUnit;
        public bool excludeWatcher;

        // Status flags
        public bool hasHaste;
        public bool hasSlow;

        public bool isTargeted;
    }


    List<SimBattleUnit> BattleUnits = new List<SimBattleUnit>();
    List<SimTurnEntry> TurnSimulation()
    {

        BattleUnits.Clear(); // empty the valid BattleUnits list
        // generate list of valid battle units to show
        int[] length_array = new int[0x1f];
        // Build BattleUnits list - should only contain characters who should appear on Turn list
        for (int i = 0; i < length_array.Length; i++)
        {
            SimBattleUnit chr = new SimBattleUnit();
            chr.chr_id = i;

            Chr* chr_struct = FFX2.FhCall.MsGetChr.fnptr!((uint)i);
            chr.base_addr = (int)chr_struct;

            chr.mon_id = *(ushort*)(chr.base_addr + 0xe);
            chr.chr_name = ReadChrName((uint)chr.chr_id);
            chr.atb_remaining = ReadATBValue((uint)chr.chr_id);
            chr.hasHpRemaining = *(int*)(chr.base_addr + 0x3b4) > 0;
            chr.isActualUnit = *(byte*)(chr.base_addr + 0x1784) == 1;
            // check Watcher mon id, and if flag is 0
            if ((chr.mon_id == 0x10A1 || chr.mon_id == 0x10E9 || chr.mon_id == 0x10EA) && (*(byte*)(chr.base_addr + 0x1788) == 0))
            {
                chr.excludeWatcher = true;
            }

            chr.hasHaste = *(sbyte*)(chr.base_addr + 0x43c) != 0;
            chr.hasSlow = *(sbyte*)(chr.base_addr + 0x43d) != 0;

            if (chr.isActualUnit && chr.hasHpRemaining && !chr.excludeWatcher)
            {
                BattleUnits.Add(chr);
            }
        }
        // You now have a list of BattleUnits that can/should appear on the turn list


        int sim_time = 0; //time starting point
        List<SimTurnEntry> turn_order = new List<SimTurnEntry>(); // Create a List<TurnEntry> This will be returned so render_imgui can build a window with CTBStyleBars and names
        // begin simulating turns -  A turn entry contains a chr_id, their name and a timeline value for CTBStyleBar
        for (int i = 0; i < TURNS_TO_SHOW; i++)
        {

            SimTurnEntry fallbackTurn = new SimTurnEntry();
            fallbackTurn.chr_id = 0;
            fallbackTurn.time = 0;
            fallbackTurn.chr_name = "Yuna";
            fallbackTurn.is_Targeted = false;

            //ensure BattleUnits not empty before proceeding
            if (BattleUnits.Count == 0)
            {

                turn_order.Add(fallbackTurn);
                return turn_order;

            }

            //var actingUnit = BattleUnits.FirstOrDefault(chr => chr.atb_remaining == 0);
            var actingUnit = BattleUnits.OrderBy(chr => chr.atb_remaining).FirstOrDefault();

            if (actingUnit == null)
            {
                // try and handle gracefully
                turn_order.Add(fallbackTurn);
                return turn_order;
            }

            SimTurnEntry turn = new SimTurnEntry();
            turn.chr_id = (uint)actingUnit.chr_id;
            turn.time = sim_time;
            turn.chr_name = actingUnit.chr_name;
            turn.is_Targeted = actingUnit.isTargeted == true;
            turn_order.Add(turn);
            //Turn added to returned list of turn entries

            // Begin status effect preview
            ushort hovered_command = GetHoveredCommand(); // used for previewing status effect changes, and turn recovery

            // how their highlighted command might affect their next turn and other battle units
            for (int t = 0; t < BattleUnits.Count; t++)
            {
                BattleUnits[t].isTargeted = IsTargeted((uint)BattleUnits[t].chr_id);
            }

            int cmd_base = _MsGetComData.fnptr!(hovered_command, (byte*)0);

            uint com_dmg_data = *(uint*)(cmd_base + 0x1c);                  // get damage flags
            bool comHealsStatuses = ((com_dmg_data >> 5) & 1) != 0;
            bool comInflictsHaste = (*(byte*)(cmd_base + 0x4b) > 0) && !comHealsStatuses;      // Does command inflict Haste
            bool comInflictsSlow = (*(byte*)(cmd_base + 0x4c) > 0) && !comHealsStatuses;       // Does command inflict Slow

            uint com_exp_data = *(uint*)(cmd_base + 0x14);                  // get exp_data flags


            uint WEAK_DELAY = FhUtil.get_at<uint>(0x9F7EA0);
            uint STRONG_DELAY = FhUtil.get_at<uint>(0x9F7EA4);


            bool comWeakDelay = (com_exp_data & 0x1000) != 0;             // is weak delay flag set?
            bool comStrongDelay = (com_exp_data & 0x2000) != 0;           // is strong delay flag set?
            bool cmdDelaysNoSlow = (comWeakDelay || comStrongDelay) && !comInflictsSlow; // Does the command only delay, no Slow statuse effect chance

            bool cmdHasATBHealingOrDmg = (*(byte*)(cmd_base + 0x27)) == 4;  // Does the command target ATB
            bool comHeals = ((com_dmg_data >> 4) & 1) != 0; // does the command restore, not damage HP, MP, or ATB

            foreach (var unit in BattleUnits)
            {
                if (unit.isTargeted)
                {
                    int original_atb_rem = unit.atb_remaining;
                    if (comInflictsHaste && !cmdHasATBHealingOrDmg) { unit.hasHaste = true; }// Update Haste bool
                    if (comInflictsSlow && !cmdHasATBHealingOrDmg) { unit.hasSlow = true; }  // Update Slow bool

                    if (comWeakDelay)
                    {
                        if (cmdDelaysNoSlow) { unit.atb_remaining += (int)WEAK_DELAY; }
                        if (comInflictsSlow && !unit.hasSlow) { unit.atb_remaining += (int)WEAK_DELAY; }
                    }
                    if (comStrongDelay)
                    {
                        if (cmdDelaysNoSlow) { unit.atb_remaining += (int)STRONG_DELAY; }
                        if (comInflictsSlow && !unit.hasSlow) { unit.atb_remaining += (int)STRONG_DELAY; }
                    }


                    bool cmdTgtsATBNoHasteOrSlow = (cmdHasATBHealingOrDmg && !comInflictsHaste && !comInflictsSlow);


                    if (cmdHasATBHealingOrDmg)
                    {
                        byte cmd_power = *(byte*)(cmd_base + 0x2b);
                        float multiplier = (cmd_power / 16.0f);
                        int amount_to_modify_by = (int)((float)original_atb_rem * multiplier);

                        if (comHeals)
                        {
                            // Apply ATB healing only if Haste can actually be applied
                            if (comInflictsHaste && !unit.hasHaste)
                            {
                                unit.atb_remaining -= amount_to_modify_by;
                            }
                            if (cmdTgtsATBNoHasteOrSlow) { unit.atb_remaining -= amount_to_modify_by; }
                        }
                        else
                        {
                            // Apply ATB damage only if Slow can actually be applied
                            if (comInflictsSlow && !unit.hasSlow)
                            {
                                unit.atb_remaining += amount_to_modify_by;
                            }
                            if (cmdTgtsATBNoHasteOrSlow) { unit.atb_remaining += amount_to_modify_by; }
                        }
                    }
                }
            }


            //process turn - recovery time
            if (i == 0)
            {
                // update the units recovery time
                actingUnit.atb_remaining = SimGetATBRestTime((uint)actingUnit.chr_id, hovered_command, true);
            }
            else
            {
                // update the units recovery time
                actingUnit.atb_remaining = SimGetATBRestTime((uint)actingUnit.chr_id, 0x302C, false);
            }


            // Find next time advancement (smallest ATB remaining value until 0)
            int next_turn_value = BattleUnits              // from battle_units List<SimBattleUnit>
            .Min(unit => unit.atb_remaining);               // Find the minimum atb_remaining value

            // Advance time - deduct the smallest ATB remaining value from ALL characters - next chr now has atb_remaining of 0
            for (int iterator = 0; iterator < BattleUnits.Count; iterator++)
            {
                BattleUnits[iterator].atb_remaining -= next_turn_value;
            }

            sim_time += next_turn_value;

        }

        return turn_order;
    }

    public int SimGetATBRestTime(uint chr_id, uint command_id, bool evaluate_spherechange)
    {
        int recovery_time;
        SimBattleUnit? BattleUnit = BattleUnits.FirstOrDefault(chr => chr.chr_id == chr_id);
        if (BattleUnit == null)
        {
            _logger.Info("SimGetATBRestTime: BattleUnit Null");
            return 0;
        }

        int cmd_base_address = _MsGetComData.fnptr!(command_id, (byte*)(0));
        int cmd_recovery_time = (int)(*(ushort*)(cmd_base_address + 0x22) * 10000);
        byte agility = (*(byte*)(BattleUnit.base_addr + 0x39a));

        // Build custom divisor - as defined in ATBRecovery_Main.cs
        double divisor;
        //if agility is over 100, use a stronger taper that means higher agility stats don't reduce recovery time as much.
        if (agility > 100)
        {
            divisor = Math.Pow(agility + 125, 0.85) + 1;
        }
        else
        {
            //if agility is 99 or less, use vanilla divisor
            divisor = agility + 1;
        }
        uint agility_divisor = (uint)Math.Round(divisor);

        recovery_time = int.Clamp((int)((cmd_recovery_time / agility_divisor)), 0, 99999);

        if (BattleUnit.hasHaste) { recovery_time = recovery_time / 2; }
        if (BattleUnit.hasSlow) { recovery_time = recovery_time * 2; }

        // percentage reduction -- used in auto-abilties that reduce recovery time
        int percent_reduction = calc_aa_cmd_recov_reduction(BattleUnit.base_addr, command_id, (int)cmd_base_address);
        //apply auto ability reduction
        recovery_time = ((100 - percent_reduction) * recovery_time) / 100;


        // calculate recovery time if spherechanging
        byte spherechange_menu_open = FhUtil.get_at<byte>(0x9F6000);
        ushort highlighted_dressphere = 0x5001;
        switch (chr_id)
        {
            case 0: // Yuna
                highlighted_dressphere = FhUtil.get_at<ushort>(0xA006F6);
                break;
            case 1: // Rikku
                highlighted_dressphere = FhUtil.get_at<ushort>(0xA00776);
                break;
            case 2: // Paine
                highlighted_dressphere = FhUtil.get_at<ushort>(0xA007F6);
                break;
        }


        if (spherechange_menu_open == 1 && evaluate_spherechange)
        {
            int job_base_address = GetDressphereJobData(highlighted_dressphere);
            if (job_base_address != 0)
            {
                byte[] agility_growth_constants = new byte[5];

                for (int i = 0; i < 5; i++)
                {
                    byte agl_constant = *(byte*)(job_base_address + 0x28 + i);
                    agility_growth_constants[i] = agl_constant;
                }

                byte chr_level = *(byte*)(BattleUnit.base_addr + 0x380);
                //e.g berserker
                byte ac0 = agility_growth_constants[0]; // 0 or 1, gets divided by 10 to usually give 0 or 0.1
                byte ac1 = agility_growth_constants[1]; //80
                byte ac2 = agility_growth_constants[2]; //58
                byte ac3 = agility_growth_constants[3]; //200
                byte ac4 = agility_growth_constants[4]; //4

                float ac0f = ac0 / 10f;
                float ac1f = ac1 == 0 ? 1f : ac1;
                float ac3f = ac3 == 0 ? 1f : ac3;
                float ac4f = ac4 == 0 ? 1f : ac4;
                float ds_agility = (chr_level * ac0f) + ((chr_level / ac1f) + ac2) - ((chr_level * chr_level) / 16f / ac3f / ac4f);

                recovery_time = (int)((SPHERECHANGE_ATB_COST * 10000) / (ds_agility + 1f));
                if (BattleUnit.hasHaste) { recovery_time = recovery_time / 2; }
                if (BattleUnit.hasSlow) { recovery_time = recovery_time * 2; }
            }
        }// end if spherechange recovery

        return recovery_time;
    }


    int GetDressphereJobData(ushort dressphere_id)
    {
        int job_data_address;

        int job_bin_addr = FhUtil.get_at<int>(0x9F8188);// read job.bin pointer


        uint ds_id = (uint)(dressphere_id & 0xfff);
        uint header_size = 32;
        uint struct_size = 0xe4;

        job_data_address = (int)(job_bin_addr + header_size + (ds_id * struct_size));

        return job_data_address;
    }

    // returns true if chr_id is being targeted
    public bool IsTargeted(uint chr_id)
    {
        uint targeted_chrs_field = FhUtil.get_at<uint>(0xdb64B8);
        uint[] targeted_chrs = new uint[31];

        for (int i = 0; i < targeted_chrs.Length; i++)
        {
            targeted_chrs[i] = (targeted_chrs_field >> i) & 1;
        }

        if (targeted_chrs[chr_id] == 1)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    //returns the id of which command is being hovered over, used to update the view when current character hovers over different commands
    ushort GetHoveredCommand()
    {
        ushort sub = FhUtil.get_at<ushort>(0xdb6388);
        ushort main = FhUtil.get_at<ushort>(0xdb6380);

        return (sub != 0x00FF && sub != 0xFF00)
            ? sub
            : main;
    }

    //function to read character's name string, stored in BattleUnit - keep for debugging
    public unsafe string ReadChrName(uint chr_id)
    {
        Chr* chr = FFX2.FhCall.MsGetChr.fnptr!(chr_id);
        int chr_base_addr = (int)chr;
        //pointer to start of Chr name string
        byte* p = (byte*)(chr_base_addr + 0x358);
        Span<byte> buf = stackalloc byte[40];

        // read character bytes into buffer
        int len = 0;
        for (int i = 0; i < 16; i++)
        {
            byte b = p[i];
            if (b == 0) break;
            buf[len++] = b;
        }

        // create Span for Fh decoded string
        Span<byte> decoded_string = stackalloc byte[40];
        // Decode the bytes from FFXX-2 encoding to normal ASCII
        FhEncoding.decode(buf, decoded_string, FhLangId.English, FhGameId.FFX2);

        return System.Text.Encoding.ASCII.GetString(decoded_string.Slice(0, len));
    }

    uint GetCharacterColor(int chrId)
    {
        return chrId switch
        {
            0 => ImGui.ColorConvertFloat4ToU32(new Vector4(1.0f, 0.25f, 0.55f, 1f)), // red/pink - Yuna
            1 => ImGui.ColorConvertFloat4ToU32(new Vector4(1.0f, 0.63f, 0.04f, 1f)), // yellow - Rikku
            2 => ImGui.ColorConvertFloat4ToU32(new Vector4(0.5f, 0.4f, 1.0f, 1f)),   // purple - Paine
            3 => ImGui.ColorConvertFloat4ToU32(new Vector4(0.6f, 0.15f, 0.3f, 1f)),   // darker pink - Pistil?
            4 => ImGui.ColorConvertFloat4ToU32(new Vector4(0.6f, 0.15f, 0.3f, 1f)),   // darker pink - Pistil?
            5 => ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 0.8f, 0.3f, 1f)),   // gold - Smasher/Crusher?
            6 => ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 0.8f, 0.3f, 1f)),   // gold - Smasher/Crusher?
            7 => ImGui.ColorConvertFloat4ToU32(new Vector4(0.4f, 0.25f, 0.65f, 1f)),   // darker purple - Dextral/Sinistral?
            8 => ImGui.ColorConvertFloat4ToU32(new Vector4(0.4f, 0.25f, 0.65f, 1f)),   // gold - Dextral/Sinistral?
            _ => ImGui.ColorConvertFloat4ToU32(new Vector4(0.8f, 0.8f, 0.8f, 1f)), // enemies / fallback
        };
    }

    private int[] allowedSteps = new int[]
{
    -3, -2, -1, 0, 1, 2, 3, 4, 5
};

    // Positions and sizes written as you'd measure them on a 1920x1080 screenshot
    static readonly Vector2 WINDOW_POS_1080 = new(1170f, 820f); // top-left corner
    static readonly Vector2 WINDOW_SIZE_1080 = new(615f, 45f);

    // TURN ORDER WINDOW RENDERING --------------------------------------------------
    public override void render_imgui()
    {
        base.render_imgui();
        int num_allies_ready = FhUtil.get_at<int>(0xDB6480);

        // if a player character has a turn - show the turn order window
        if (num_allies_ready != 0)
        {

            var viewport = ImGui.GetMainViewport();
            Vector2 display = viewport.Size;
            if (display.X <= 0 || display.Y <= 0) return; // minimised

            // The game draws a 16:9 picture; fit that inside the window (handles ultrawide / 16:10)
            float gameH = MathF.Min(display.Y, display.X / (16f / 9f));
            float gameW = gameH * (16f / 9f);
            Vector2 origin = viewport.Pos + (display - new Vector2(gameW, gameH)) * 0.5f;

            float s = gameH / 1080f; // 1.0 at 1080p, 0.667 at 720p, 2.0 at 4K - multiply pixel sizes by this

            ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.18f, 0.28f, 0.15f, 0.0f)); // Green
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 2) * s);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0.0f);

            ImGui.SetNextWindowPos(origin + WINDOW_POS_1080 * s);
            ImGui.SetNextWindowSize(WINDOW_SIZE_1080 * s);
            // Turn list, musical staff style
            ImGui.Begin(
                "TurnOrderStaff",
                ImGuiWindowFlags.NoTitleBar |
                ImGuiWindowFlags.NoResize |
                ImGuiWindowFlags.NoMove |            // can't be dragged off its anchor
                ImGuiWindowFlags.NoSavedSettings |   // don't write/restore position from imgui.ini
                ImGuiWindowFlags.NoScrollbar |
                ImGuiWindowFlags.NoScrollWithMouse |
                ImGuiWindowFlags.NoFocusOnAppearing |
                ImGuiWindowFlags.NoCollapse
            );

            var draw = ImGui.GetWindowDrawList();
            Vector2 canvasPos = ImGui.GetCursorScreenPos();
            Vector2 canvasSize = ImGui.GetContentRegionAvail();
            Vector2 pos = ImGui.GetWindowPos();
            Vector2 size = ImGui.GetWindowSize();

            // gradient background
            uint bgLeft = ImGui.GetColorU32(new Vector4(0.18f, 0.28f, 0.15f, 0.2f)); // low alpha
            uint bgMid = ImGui.GetColorU32(new Vector4(0.18f, 0.28f, 0.15f, 1.0f)); // full alpha
            uint bgRight = ImGui.GetColorU32(new Vector4(0.18f, 0.28f, 0.15f, 0.2f)); // low alpha

            draw.AddRectFilledMultiColor( // Left half
                new Vector2(canvasPos.X, canvasPos.Y),
                new Vector2(canvasPos.X + canvasSize.X * 0.5f, canvasPos.Y + canvasSize.Y),
                bgLeft, bgMid, bgMid, bgLeft
            );

            draw.AddRectFilledMultiColor( // Right half
            new Vector2(canvasPos.X + canvasSize.X * 0.5f, canvasPos.Y),
            new Vector2(canvasPos.X + canvasSize.X, canvasPos.Y + canvasSize.Y),
            bgMid, bgRight, bgRight, bgMid
            );


            // Draw top and bottom yellow gradient border
            float win_border_thickness = 2.5f * s;
            // Colors with varying alpha
            uint colLeft = ImGui.GetColorU32(new Vector4(0.7f, 0.7f, 0f, 0.4f)); // low alpha
            uint colMid = ImGui.GetColorU32(new Vector4(0.7f, 0.7f, 0f, 1.0f)); // full alpha
            uint colRight = ImGui.GetColorU32(new Vector4(0.7f, 0.7f, 0f, 0.4f)); // low alpha

            float y = pos.Y;

            // gradient - top window border
            draw.AddRectFilledMultiColor( // Left half
                new Vector2(pos.X, y),
                new Vector2(pos.X + size.X * 0.5f, y + win_border_thickness),
                colLeft, colMid, colMid, colLeft
            );
            draw.AddRectFilledMultiColor( // Right half
                new Vector2(pos.X + size.X * 0.5f, y),
                new Vector2(pos.X + size.X, y + win_border_thickness),
                colMid, colRight, colRight, colMid
            );
            // gradient - bottom window border
            float yBottom = pos.Y + size.Y - win_border_thickness;
            draw.AddRectFilledMultiColor( //Left half
                new Vector2(pos.X, yBottom),
                new Vector2(pos.X + size.X * 0.5f, yBottom + win_border_thickness),
                colLeft, colMid, colMid, colLeft
            );
            draw.AddRectFilledMultiColor( // Right half
                new Vector2(pos.X + size.X * 0.5f, yBottom),
                new Vector2(pos.X + size.X, yBottom + win_border_thickness),
                colMid, colRight, colRight, colMid
            );


            // Start drawing musical notes sheet
            float padding = 4f * s;
            float timelineStartX = canvasPos.X + padding;
            float timelineEndX = canvasPos.X + canvasSize.X - padding;
            float timelineWidth = timelineEndX - timelineStartX;

            // Staff setup
            float centerY = canvasPos.Y + canvasSize.Y * 0.5f;
            float staffSpacing = 6f * s; // distance between lines
            float thinLine = MathF.Max(1f, s); // never thinner than 1 real pixel

            // Draw the 5 staff lines
            for (int i = -2; i <= 2; i++)
            {
                float y2 = centerY + i * staffSpacing;

                draw.AddLine(
                    new Vector2(timelineStartX, y2),
                    new Vector2(timelineEndX, y2),
                    ImGui.ColorConvertFloat4ToU32(new Vector4(0.7f, 0.7f, 0.8f, 0.2f)),
                    thinLine
                );
            }

            // Turn data
            var turnList = TurnSimulation();

            // ordered mapping
            var orderedChars = turnList
            .Select(t => (int)t.chr_id)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

            Dictionary<int, int> pitchMapFrame = new();

            for (int i = 0; i < orderedChars.Count; i++)
            {
                int chrId = orderedChars[i];

                int index = Math.Min(i, allowedSteps.Length - 1);
                pitchMapFrame[chrId] = allowedSteps[index];
            }

            float minTime = turnList.Min(t => t.time);
            float maxTime = turnList.Max(t => t.time);

            float Normalize(float t)
            {
                if (maxTime - minTime < 0.001f) return 0f;
                return (t - minTime) / (maxTime - minTime);
            }

            // Draw notes
            for (int i = 0; i < turnList.Count; i++)
            {
                var entry = turnList[i];
                int chrId = (int)entry.chr_id;

                float norm = Normalize(entry.time);
                float x = timelineStartX + norm * timelineWidth;

                bool isTarget = turnList[i].is_Targeted;

                float radius = (isTarget ? 5.0f : 4.2f) * s;
                float pulse = (float)((Math.Sin(ImGui.GetTime() * 8) + 1) * 0.5);

                if (isTarget)
                {
                    radius += pulse * 1.2f * s;
                }

                uint color = GetCharacterColor(chrId);

                int step = pitchMapFrame[chrId];

                // Each step is half a staff spacing (lines + spaces)
                float y3 = centerY + step * (staffSpacing * 0.5f);


                // Stem direction (like real notation)
                float stemInset = 1.0f * s; // tweak this (0.3–1.0 range)
                bool stemUp = step < 0;

                // Base + pulse growth
                float baseStemLength = 12.0f * s;
                float extraStem = isTarget ? (pulse * 4.0f * s) : 0.0f; // tweak 4.0f for intensity
                float stemLength = baseStemLength + extraStem;
                float stem_thickness = (isTarget ? (2.5f + pulse * 0.5f) : 2.5f) * s;

                // draw note head outline
                uint note_outline_color = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.5f));
                draw.AddCircleFilled(new Vector2(x, y3), radius + 1.0f * s, note_outline_color, 16);

                //draw stem outline
                if (stemUp)
                {
                    draw.AddLine(
                        new Vector2(x + radius - stemInset, y3),
                        new Vector2(x + radius - stemInset, y3 - stemLength - 0.5f * s),
                        note_outline_color,
                        stem_thickness + 2.0f * s
                    );
                }
                else
                {
                    draw.AddLine(
                        new Vector2(x - radius + stemInset, y3),
                        new Vector2(x - radius + stemInset, y3 + stemLength + 0.5f * s),
                        note_outline_color,
                        stem_thickness + 2.0f * s
                        );
                }

                // Draw note head
                draw.AddCircleFilled(new Vector2(x, y3), radius, color, 16);

                // draw stem
                if (stemUp)
                {
                    draw.AddLine(
                        new Vector2(x + radius - stemInset, y3),
                        new Vector2(x + radius - stemInset, y3 - stemLength),
                        color,
                        stem_thickness
                    );
                }
                else
                {
                    draw.AddLine(
                        new Vector2(x - radius + stemInset, y3),
                        new Vector2(x - radius + stemInset, y3 + stemLength),
                        color,
                        stem_thickness
                    );
                }

                // Optional: ledger lines if outside staff
                if (step <= -5 || step >= 5)
                {
                    float ledgerY = y3;

                    draw.AddLine(
                        new Vector2(x - 6 * s, ledgerY),
                        new Vector2(x + 6 * s, ledgerY),
                        ImGui.ColorConvertFloat4ToU32(new Vector4(0.8f, 0.8f, 0.9f, 0.3f)),
                        thinLine
                    );
                }
            }


            ImGui.End();
            ImGui.PopStyleVar(2);
            ImGui.PopStyleColor(1);
        }
    }
}


