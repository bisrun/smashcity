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
static func create(stage: StageData, cfg: Dictionary, design: Dictionary = {}) -> RefCounted:
	var sim: RefCounted = Impl.new()
	sim.setup(stage, cfg, design)
	return sim


## 숲이나 공원인 셀인지. 판정(Sim.cs 의 IsPark)과 같은 기준이어야 한다. 화면이 같은 기준으로 그린다.
static func is_park(cell: Dictionary) -> bool:
	return bool(cell.get("empty", false)) and int(cell.get("hp", 1)) <= 1 and not bool(cell.get("landmark", false))
