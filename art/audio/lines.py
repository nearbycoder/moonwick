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
    # coming back after quitting within 20 s of a fall of over 30 m
    'ragequit_1': "You left in a hurry last time. The fall's still here.",
    'ragequit_2': "Oh, you're back. I thought that one might have done it.",
    'ragequit_3': "Walked off after that fall, did you? Fair. Up you go.",

    # little tutorials, said once
    'tut_puff': "Jump again in the air. Your lantern's got a puff in it.",
    'tut_float': "Hold jump while you fall. Hot air rises. So can you, a bit.",
    'tut_clamber': "Hands work too. Reach for the ledge.",
    'tut_recall': "Embers buy you a trip back to the last beacon. Spend them like they're your last.",

    # little tutorials for each zone's new thing, said once, the first time it's the next stop (crumble, lightning, moth-glass,
    # gusts and low gravity are taught by their zone's arrival line)
    'tut_updraft': "Warm air rising. Hold jump in it and let it carry you.",
    'tut_bounce': "Soft things throw you back. Hold jump to go higher.",
    'tut_sway': "Kites sway. Jump as it swings toward you, not away.",
    'tut_spin': "That turns. Ride it round and jump when it lines up.",
    'tut_flap': "The books open and shut. Count, then go.",
    'tut_sink': "That sinks under you. Don't stand about.",
    'tut_slippery': "That's slick. Your feet won't stop when you do.",
    'tut_horn': "Horns blow you about. Let the blast pass, then go.",
    'tut_icicle': "Icicles drop if you linger underneath. So don't.",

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
    'fall_s_5': "Down a bit. Up a bit. That's climbing.",
    'fall_s_6': "That's not falling. That's sitting down quickly.",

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

    # falls with a cause, when the cause came within 3 s of leaving the ground: knocked off (lightning, icicles, horns,
    # gusts), sugar that crumbled, a book that shut, moth-glass that went out, slipping off ice or ink
    'fall_knock_1': "Not your fault. Still your problem.",
    'fall_knock_2': "Knocked clean off. The sky's got opinions about you.",
    'fall_knock_3': "You were doing fine. The weather had other plans.",
    'fall_crumble_1': "I did say not to trust the sugar.",
    'fall_crumble_2': "Sugar. Sweet, cheap, and gone in a second.",
    'fall_crumble_3': "Don't stand about on sugar, Wick. It won't wait for you.",
    'fall_flap_1': "Shut in your face. Typical library.",
    'fall_flap_2': "Mind the books. They close when they please.",
    'fall_flap_3': "Read the room. Or at least the book.",
    'fall_glass_1': "Keep your light on the glass. It forgets you otherwise.",
    'fall_glass_2': "Out of the light, out of the world. Glass is funny like that.",
    'fall_glass_3': "Low flame, no floor. Mind your heat.",
    'fall_slip_1': "Tin feet and slippery things. Never a happy marriage.",
    'fall_slip_2': "Slipped right off. Graceful, in its way.",
    'fall_slip_3': "Once you're sliding, you're not stopping. You're hoping.",

    # a clamber that saved a drop of 6 m or more
    'caught_1': "Caught it. Hands are good for something.",
    'caught_2': "Ooh. By the fingertips.",
    'caught_3': "That was nearly a very long walk back.",

    # falling past a beacon you lit, in a fall of over 40 m (said mid-fall, so short)
    'past_beacon_1': "There goes your beacon. Wave as you pass.",
    'past_beacon_2': "Your beacon's up there. You're not.",
    'past_beacon_3': "Past the light. Keep going, I'll wait.",

    # landing more than 60 m below your best, from within 5 m of it
    'best_lost_1': "You were so close to your best. Were.",
    'best_lost_2': "That was the highest you'd ever been. Remember it fondly.",
    'best_lost_3': "All that height. I'll keep the memory for you.",

    # falling at the same place again and again
    'repeat_1': "Same jump. Same result. Same Wick.",
    'repeat_2': "That jump has your number.",
    'repeat_3': "Try it differently. Or the same, but harder.",
    'repeat_4': "You and that jump. It's becoming a relationship.",
    'repeat_5': "Again. It's not getting any shorter, Wick.",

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
