extends Node2D
var jobs = []
var i = -1
var wait = 0
var rect = ColorRect.new()
func tex(n):
	var im = Image.load_from_file(ProjectSettings.globalize_path("res://" + n + ".jpg"))
	im.generate_mipmaps()
	return ImageTexture.create_from_image(im)
func _ready():
	AudioServer.set_bus_mute(0, true)
	rect.size = Vector2(1440, 960)
	add_child(rect)
	var only = OS.get_cmdline_user_args()
	var t = {"day": tex("day"), "night": tex("night"), "dusk": tex("dusk")}
	var code = FileAccess.get_file_as_string("res://d.txt")
	for d in range(1, 11):
		if only.size() > 0 and not (str(d) in only): continue
		for v in 6:
			jobs.append([d, v, code.replace("DESIGN_NUMBER", str(d)), t["night" if v % 3 == 2 else "day"]])
func _process(_d):
	if i >= 0:
		wait += 1
		if wait < 3: return
		get_viewport().get_texture().get_image().save_png("res://out_%02d_%d.png" % [jobs[i][0], jobs[i][1]])
	i += 1
	wait = 0
	if i >= jobs.size():
		get_tree().quit()
		return
	var s = Shader.new()
	s.code = jobs[i][2]
	var m = ShaderMaterial.new()
	m.shader = s
	m.set_shader_parameter("view", jobs[i][1] % 3)
	m.set_shader_parameter("only_light", jobs[i][1] >= 3)
	m.set_shader_parameter("back", jobs[i][3])
	rect.material = m
