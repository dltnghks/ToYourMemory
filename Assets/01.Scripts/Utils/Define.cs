public enum GameState
{
    Boot,
    Title,
    ChapterSelect,
    Playing,
    Puzzle,
    Paused,
    Cutscene,
    Ending
}

public enum BootStartMode
{
    Title,
    ChapterSelect,
    Chapter,
    Ending,
    StayInBoot
}

public enum SceneId
{
    None,
    Boot,
    Title,
    ChapterSelect,
    Chapter01Attic,
    Chapter02Stairs,
    Chapter03LivingRoom,
    Chapter04Hallway,
    Chapter05OwnerRoom,
    Ending,
    DevelopBoot,
    TestScene,
    FeatureTestHub
}

public enum ChapterId
{
    None,
    Attic,
    Stairs,
    LivingRoom,
    Hallway,
    OwnerRoom
}

public enum PuzzleState
{
    Locked,
    Available,
    InProgress,
    Completed,
    Rewarded,
    Solved
}

public enum PlayerMoveState
{
    Idle,
    Move,
    Jump,
    Push,
    Pull
}

public enum AudioChannel
{
    Master,
    Bgm,
    Ambience,
    Sfx,
    Ui,
    Voice
}

public enum SoundId
{
    None = 0,
    TitleBgm = 1,
    Chapter01Bgm = 2,
    Chapter01Ambience = 3,
    UiSelect = 4,
    UiConfirm = 5,
    UiCancel = 6,
    PlayerFootstep = 7,
    PlayerLand = 8,
    PlayerRespawn = 9,
    ObjectMove = 10,
    Chapter01MusicBox = 11,
    ObjectSlide = 12,
    DoorOpen = 13,
    DoorClose = 14,
    CurtainMove = 15,
    ItemAcquired = 16,
    DustClean = 17,
    PasswordChange = 18,
    BoxOpen = 19,
    ItemPlaced = 20,
    GlassClean = 21,
    MusicBoxMiss = 22,
    MusicBoxSpringDrop = 23,
    FabricCut = 24,
    ToolUse = 25,
    PuzzleFail = 26,
    UiSliderDecrease = 27,
    UiSliderIncrease = 28,
    UiObjectClick = 29,
    UiDialogueAdvance = 30,
    UiHintCheck = 31,
    UiPaperClose = 32,
    UiPaperOpen = 33,
    PlayerJump = 34,
    BoxSlide = 35,
    MusicBoxOpen = 36,
    FabricSew = 37,
    PlacementClear = 38,
    UiDialogueText = 39,
    UiTutorialCloseGauge = 40,
    AlbumCardHover = 41
}

public enum FabricType
{
    None,
    Striped,
    Dot,
    Check
}
