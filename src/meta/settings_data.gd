class_name SettingsData
extends RefCounted
## 설정은 C# 으로 옮겼다(src/cs/SettingsData.cs). 이 파일은 GDScript 쪽이 쓰는 상수와 만드는 함수만 담는다.

const DEFAULT_PATH := "user://settings.json"
const DRAG_GAIN_MIN := 0.8
const DRAG_GAIN_MAX := 2.0

const Impl := preload("res://src/cs/SettingsData.cs")


static func open(path: String = DEFAULT_PATH) -> RefCounted:
	var settings: RefCounted = Impl.new()
	settings.open(path)
	return settings
