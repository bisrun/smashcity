class_name Sim
extends RefCounted
## 판정은 C# 으로 옮겼다(src/cs/Sim.cs).
##
## 이 파일은 아직 GDScript 로 남은 화면과 테스트가 쓰는 상수만 담는다. 그쪽을 다 옮기면 지운다.
## 판정을 만들 때는 Sim.create(stage, cfg, design) 를 쓴다.

const STEP := 1.0 / 120.0

enum BallState { WAITING, FLYING, SUNK }

const Impl := preload("res://src/cs/Sim.cs")


## C# 판정을 만들어 돌려준다. GDScript 는 C# 생성자에 인자를 넘기지 못해서 이렇게 한다.
static func create(stage: RefCounted, cfg: Dictionary, design: Dictionary = {}) -> RefCounted:
	var sim: RefCounted = Impl.new()
	sim.setup(stage, cfg, design)
	return sim
