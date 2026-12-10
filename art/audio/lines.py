"""Every line the Keeper says. The game looks clips up by id (game/Assets/Resources/Voice/<id>.ogg) and shows the text
as a subtitle, so a line without a recording still works. Keep this file and game/Assets/Scripts/Audio/Lines.cs in sync
(art/audio/voice.py check does it).

The Keeper: the old lighthouse keeper of Saltlantern, speaking through a brass tube on Wick's back. Weathered, dry,
fond, merciless. Never shouts. Short lines."""

LINES = {
    # first launch and returning
    'intro_1': "Up you go, Wick. The moon won't light itself.",
    'intro_2': "Mind the gaps. There are a great many gaps.",
    'resume_1': "Back again. Good. Up.",
    'resume_2': "You came back. I hoped you would.",
    'quit_1': "Rest, then. It'll all still be here. Unfortunately.",
    'quit_2': "Go on. I'll keep the light on.",

    # little tutorials, said once
    'tut_puff': "Jump again in the air. Your lantern's got a puff in it.",
    'tut_float': "Hold jump while you fall. Hot air rises. So can you, a bit.",
    'tut_clamber': "Hands work too. Reach for the ledge.",
    'tut_recall': "Embers buy you a trip back to the last beacon. Spend them like they're your last.",

    # arriving in each zone
    'zone_02': "Washing day. Somebody's sheets got further than their house did.",
    'zone_03': "Tea, three hundred metres up. Don't trust the sugar.",
    'zone_04': "The orchard. Wind's up. Hold onto your head.",
    'zone_05': "The old belfry. It still keeps time. It won't keep you.",
    'zone_06': "The library. Quiet, please. Fall quietly.",
    'zone_07': "Halfway. This is where most give up. You're not most. You're a lamp.",
    'zone_08': "Cloudwood. Soft-looking. It's lying.",
    'zone_09': "The foundry. If a rod starts humming, move.",
    'zone_10': "Ice. Your feet are tin. This will go badly.",
    'zone_11': "Dark now. Keep your flame on the glass. It only believes in what it can see.",
    'zone_12': "The stars. Everything's lighter up here. Mistakes too.",

    # lighting a beacon
    'beacon_1': "That's a beacon. Somewhere warm to come back to.",
    'beacon_2': "Lit. Your progress is safe. Your dignity isn't.",
    'beacon_3': "Good. Now don't undo it.",
    'beacon_4': "The old light would be proud. I'm reserving judgment.",

    # small falls, 8 to 20 metres
    'fall_s_1': "Steady.",
    'fall_s_2': "Up's the other way.",
    'fall_s_3': "That'll buff out.",
    'fall_s_4': "Mm.",

    # medium falls, 20 to 50 metres
    'fall_m_1': "There goes a minute of your life.",
    'fall_m_2': "Gravity always wins the argument. You keep starting it.",
    'fall_m_3': "I've seen gulls land better.",
    'fall_m_4': "Climbing is just falling with ambitions.",
    'fall_m_5': "You'll get it. Eventually. Statistically.",
    'fall_m_6': "The jump was fine. The landing was somewhere else.",

    # big falls, 50 to 130 metres
    'fall_l_1': "Well. That was most of the afternoon.",
    'fall_l_2': "Breathe. You don't breathe. Do it anyway.",
    'fall_l_3': "The way back up is the same. At least you know it now.",
    'fall_l_4': "I won't say anything. I'll just think it, very loudly.",
    'fall_l_5': "Every metre you lost is still up there. Go and fetch them.",
    'fall_l_6': "There's a kind of lamp that climbs again. Be that one.",

    # huge falls, over 130 metres
    'fall_h_1': "Ah. Well. I'll put the kettle on.",
    'fall_h_2': "The moon's been dark a hundred years. It can wait a little longer.",
    'fall_h_3': "From up there, that probably felt like a decision.",
    'fall_h_4': "My father fell off a ladder once. Two rungs. Never stopped talking about it. You've got stories now.",
    'fall_h_5': "That's what the beacons are for. Not that one. The higher one.",

    # falling at the same place again and again
    'repeat_1': "Same jump. Same result. Same Wick.",
    'repeat_2': "That jump has your number.",
    'repeat_3': "Try it differently. Or the same, but harder.",

    # the sea at the bottom
    'sea_1': "The sea gave you back. It didn't want you either.",
    'sea_2': "Wet tin. Back to the beacon with you.",

    # spending an ember
    'recall_1': "An ember spent. Nobody saw. I saw.",
    'recall_2': "Back to the beacon. We'll call it a tactical retreat.",
    'no_embers': "No embers left. It's legs or nothing now.",

    # picking up an ember
    'ember_1': "An ember. Keep it warm. You'll want it.",
    'ember_2': "Ooh. That was worth the risk. This time.",

    # standing still for a while
    'idle_1': "Admiring the view, or reconsidering?",
    'idle_2': "The flame burns either way, Wick.",
    'idle_3': "Take your time. The moon's not going anywhere. That's the problem.",

    # climbing well
    'streak_1': "Now you're climbing.",
    'streak_2': "Look at you go. Don't look down.",

    # the end
    'end_1': "There. Look at that. The moon's lit.",
    'end_2': "The whole coast will see it tonight. What's left of it.",
    'end_3': "Well done, little light. Well done.",
}
