class_name SaveData
extends RefCounted
## 기록은 C# 으로 옮겼다(src/cs/SaveData.cs).
##
## 이 파일은 아직 GDScript 로 남은 화면과 테스트가 쓰는 상수와 만드는 함수만 담는다. 그쪽을 다 옮기면 지운다.

const DEFAULT_PATH := "user://save.json"
const KEEP := 20
const NAME_MAX := 10

const Impl := preload("res://src/cs/SaveData.cs")


static func open(path: String = DEFAULT_PATH) -> RefCounted:
	var save: RefCounted = Impl.new()
	save.open(path)
	return save


static func insert(list: Array, entry: Dictionary, limit: int) -> int:
	return Impl.new().insert(list, entry, limit)
