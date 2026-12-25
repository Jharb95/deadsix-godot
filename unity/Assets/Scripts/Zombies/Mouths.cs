using System.Collections.Generic;

namespace DeadSix
{
    /// <summary>
    /// How wide the mouth is open during each zombie voice, 20 digits a second (0 shut .. 9 wide). Copied from the Godot
    /// version's zombie_mouths.gd, which tools/make_mouth_shapes.py made from the sound files.
    /// </summary>
    public static class Mouths
    {
        public const float Rate = 20f;

        static readonly Dictionary<string, string> open = new Dictionary<string, string>
        {
            ["zombie_attack1"] = "799888876420",
            ["zombie_attack2"] = "799888776431",
            ["zombie_attack3"] = "7999876531",
            ["zombie_breath1"] = "123456667776665567778999987776554310",
            ["zombie_breath2"] = "13456777766556789987777754210",
            ["zombie_breath3"] = "12345788655443456799767765443210",
            ["zombie_death1"] = "5789989998889888766665555432110",
            ["zombie_death2"] = "688889889988887776444310",
            ["zombie_death3"] = "6899999999998877655553100",
            ["zombie_groan1"] = "367888999998888887889877778865431",
            ["zombie_groan2"] = "24557899888888889999899999888888877765533210",
            ["zombie_groan3"] = "24566778888899999877677765421",
            ["zombie_groan4"] = "2455789999998899988888888888877888888889886665443210",
            ["zombie_groan5"] = "3567899888889988898888888888888876666554210",
            ["zombie_groan6"] = "46899999888778877777777653210",
            ["zombie_groan7"] = "246788888789877777887677666555654320",
            ["zombie_groan8"] = "235778888889999888888877897777777777655443210",
            ["zombie_growl1"] = "6998887777767666554321",
            ["zombie_growl2"] = "799888877665421",
            ["zombie_growl3"] = "688998899987777654210",
            ["zombie_growl4"] = "7998888777766654321",
            ["zombie_growl5"] = "89888887665310",
            ["zombie_scream1"] = "68999999999998876531",
            ["zombie_scream2"] = "6899999999998888886541",
            ["zombie_scream3"] = "689999999999999999876421",
            ["zombie_scream4"] = "69989999999999876531",
        };

        /// <summary>null for sounds that have nothing to do with a mouth.</summary>
        public static string Open(string sound) => open.TryGetValue(sound, out var s) ? s : null;
    }
}
