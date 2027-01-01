extends Node2D
# Arguments: two digits, size (0 small, 1 large) and landing gear (0 skids, 1 legs folded, 2 legs out); none for all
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
	var t = [tex("day"), tex("night")]
	var code = FileAccess.get_file_as_string("res://d.txt")
	for z in 2: for g in 3:
		if only.size() > 0 and not ("%d%d" % [z, g] in only): continue
		for v in 8:
			jobs.append(["%d%d" % [z, g], v, code.replace("SIZE_N", str(z)).replace("LEGS_N", str(g)), t[1 if v % 4 == 3 else 0]])
func _process(_d):
	if i >= 0:
		wait += 1
		if wait < 4: return
		get_viewport().get_texture().get_image().save_png("res://out_%s_%d.png" % [jobs[i][0], jobs[i][1]])
	i += 1
	wait = 0
	if i >= jobs.size():
		get_tree().quit()
		return
	var s = Shader.new()
	s.code = jobs[i][2]
	var m = ShaderMaterial.new()
	m.shader = s
	m.set_shader_parameter("view", jobs[i][1] % 4)
	m.set_shader_parameter("only_light", jobs[i][1] >= 4)
	m.set_shader_parameter("back", jobs[i][3])
	rect.material = m
