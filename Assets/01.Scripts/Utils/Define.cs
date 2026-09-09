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
    Rewarded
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
    None,
    TitleBgm,
    Chapter01Bgm,
    Chapter01Ambience,
    UiSelect,
    UiConfirm,
    UiCancel,
    PlayerFootstep,
    PlayerLand,
    PlayerRespawn,
    ObjectMove
}

public enum FabricType
{
    None,
    Striped,
    Dot,
    Check
}
