namespace Content.Shared.Preferences
{
    /// <summary>
    /// The spawn priority preference for a profile. Stored in database!
    /// </summary>
    public enum SpawnPriorityPreference
    {
        ///////////////////////
        /// DO NOT TOUCH!!! ///
        ///////////////////////
        None = 0,
        Arrivals = 1,
        Cryosleep = 2,
        // #Cythisiax Added - fork personal bunkers: start inside your own bunker if this character has one,
        // otherwise your job spawn (append only: the value is stored in the database)
        Bunker = 3,
    }
}
