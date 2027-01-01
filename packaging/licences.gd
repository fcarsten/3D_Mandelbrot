extends SceneTree
# Writes the licence texts of Godot and all libraries in it, as the engine knows them, to the file given after "--".

func _init() -> void:
	var out := FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	out.store_string("This program is made with Godot Engine, https://godotengine.org\n\n%s\n" % Engine.get_license_text())
	out.store_string("\n\nParts of Godot Engine by others\n===============================\n")
	for part in Engine.get_copyright_info():
		out.store_string("\n%s\n" % part.name)
		for p in part.parts:
			for c in p.copyright:
				out.store_string("  (c) %s\n" % c)
			out.store_string("  Licence: %s\n" % p.license)
	out.store_string("\n\nTexts of these licences\n=======================\n")
	var texts := Engine.get_license_info()
	for key in texts:
		out.store_string("\n--- %s ---\n\n%s\n" % [key, texts[key]])
	quit()
