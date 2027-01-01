extends Node2D
var jobs = []
var i = -1
var wait = 0
var rect = ColorRect.new()
var tx = []
var t0 = 0
func _ready():
	AudioServer.set_bus_mute(0, true)
	rect.size = Vector2(1440, 960)
	add_child(rect)
	for n in 5:
		var im = Image.load_from_file(ProjectSettings.globalize_path("res://bg%d.jpg" % n))
		im.generate_mipmaps()
		tx.append(ImageTexture.create_from_image(im))
	var only = OS.get_cmdline_user_args()
	var code = FileAccess.get_file_as_string("res://d.txt")
	for c in 2: for z in 2: for s in 5:
		if only.size() > 0 and not ("%d%d%d" % [c, z, s] in only) and not ("c%d" % c in only): continue
		for v in 4:
			jobs.append([c, z, s, v, code.replace("CONCEPT_N", str(c)).replace("SIZE_N", str(z)).replace("STYLE_N", str(s))])
func _process(_d):
	if i >= 0:
		wait += 1
		if wait == 2: t0 = Time.get_ticks_msec()
		if wait < 4: return
		var j = jobs[i]
		get_viewport().get_texture().get_image().save_png("res://out_%d%d%d_%d.png" % [j[0], j[1], j[2], j[3]])
		if j[3] == 0: print("%d%d%d: %d ms" % [j[0], j[1], j[2], Time.get_ticks_msec() - t0])
	i += 1
	wait = 0
	if i >= jobs.size():
		get_tree().quit()
		return
	var s = Shader.new()
	s.code = jobs[i][4]
	var m = ShaderMaterial.new()
	m.shader = s
	m.set_shader_parameter("view", jobs[i][3] % 2)
	m.set_shader_parameter("only_light", jobs[i][3] >= 2)
	m.set_shader_parameter("back", tx[jobs[i][2]])
	rect.material = m
