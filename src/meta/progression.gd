class_name Progression
extends RefCounted
## 성장 규칙은 C# 으로 옮겼다(src/cs/Progression.cs). 이 파일은 GDScript 쪽이 쓰는 만드는 함수만 담는다.

const PATH := "res://assets/progression.json"

const Impl := preload("res://src/cs/Progression.cs")


static func open(path: String = PATH) -> RefCounted:
	var prog: RefCounted = Impl.new()
	prog.open(path)
	return prog
