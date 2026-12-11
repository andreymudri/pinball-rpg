extends Node2D
## Flipper-feel prototype (Godot side of the engine bake-off).
## The whole scene is built in code so it stays a 1:1 match with
## unity/Assets/Prototype/PinballPrototype.cs. All units are pixels on a
## 720x1280 portrait field, y pointing down. See docs/prototype-spec.md.

# ---- tuning: keep identical to the Unity version -------------------------
const W := 720.0
const H := 1280.0
const HUD_TOP := 1120.0
const GRAVITY := 1400.0            # px/s^2
const BALL_R := 18.0
const FLIPPER_LEN := 150.0
const FLIPPER_ANGLE_DEG := 30.0    # rest = blade 30 deg down, up = 30 deg up
const FLIP_TIME := 0.07            # seconds from rest to up
const FLIP_HOLD := 0.10
const FLIP_COOLDOWN := 0.05
const AUTO_FLIP_RADIUS := 175.0
const POWER_CHARGE_TIME := 0.6
const POWER_SPEED := 2600.0
const POWER_MULT := 3.0
const POWER_DURATION := 1.0
const BASE_DAMAGE := 10.0
const BUMPER_KICK := 250.0
const ENEMY_RADIUS := 48.0
const ENEMY_HP := 120
const RESPAWN_DELAY := 2.0
const STRESS_SPEED := 4000.0
const STRESS_INTERVAL := 1.5
const LEFT_PIVOT := Vector2(180, 1020)
const RIGHT_PIVOT := Vector2(540, 1020)

const ST_REST := 0
const ST_UP := 1
const ST_HOLD := 2
const ST_DOWN := 3


class Flipper extends RefCounted:
	var body: AnimatableBody2D
	var pivot: Vector2
	var side: int            # -1 = left (blade points +x), +1 = right (blade points -x)
	var rest_angle: float
	var up_angle: float
	var angle: float
	var state: int = 0
	var timer: float = 0.0
	var omega: float = 0.0


class Enemy extends RefCounted:
	var body: StaticBody2D
	var shape: CollisionShape2D
	var visual: Polygon2D
	var label: Label
	var hp: int
	var respawn: float = 0.0


class Member extends RefCounted:
	var name: String
	var color: Color
	var need: float          # combo hits to fill the gauge
	var dmg: int
	var gauge: float = 0.0
	var button: Button


var ball: RigidBody2D
var flippers: Array[Flipper] = []
var enemies: Array[Enemy] = []
var party: Array[Member] = []

var charging := false
var charge := 0.0
var power_timer := 0.0
var stress := false
var stress_timer := 0.0
var assist := true

var hits := 0
var combo := 0
var best_combo := 0
var drains := 0
var tunnels := 0
var kills := 0
var max_speed := 0.0
var log_timer := 10.0

var stats_label: Label
var charge_bar: ColorRect
var stress_button: Button
var assist_button: Button


func _ready() -> void:
	randomize()
	RenderingServer.set_default_clear_color(Color(0.07, 0.08, 0.12))
	_build_walls()
	_build_flippers()
	_build_enemies()
	_build_ball()
	_build_hud()
	_respawn_ball()


# ---- construction -------------------------------------------------------

func _mat(bounce: float, friction: float) -> PhysicsMaterial:
	var m := PhysicsMaterial.new()
	m.bounce = bounce
	m.friction = friction
	return m


func _circle_poly(r: float, color: Color, steps := 24) -> Polygon2D:
	var pts := PackedVector2Array()
	for i in steps:
		pts.append(Vector2.from_angle(TAU * i / steps) * r)
	var p := Polygon2D.new()
	p.polygon = pts
	p.color = color
	return p


func _build_walls() -> void:
	var segs := [
		[Vector2(20, 120), Vector2(20, 880)],
		[Vector2(20, 880), Vector2(170, 1010)],
		[Vector2(700, 120), Vector2(700, 880)],
		[Vector2(700, 880), Vector2(550, 1010)],
		[Vector2(20, 120), Vector2(120, 20)],
		[Vector2(120, 20), Vector2(600, 20)],
		[Vector2(600, 20), Vector2(700, 120)],
	]
	var walls := StaticBody2D.new()
	walls.physics_material_override = _mat(0.4, 0.1)
	add_child(walls)
	for s in segs:
		var seg := SegmentShape2D.new()
		seg.a = s[0]
		seg.b = s[1]
		var cs := CollisionShape2D.new()
		cs.shape = seg
		walls.add_child(cs)
		var line := Line2D.new()
		line.points = PackedVector2Array([s[0], s[1]])
		line.width = 6.0
		line.default_color = Color(0.55, 0.65, 0.9)
		add_child(line)


func _build_flippers() -> void:
	for side in [-1, 1]:
		var f := Flipper.new()
		f.side = side
		f.pivot = LEFT_PIVOT if side == -1 else RIGHT_PIVOT
		f.rest_angle = deg_to_rad(-side * FLIPPER_ANGLE_DEG)
		f.up_angle = deg_to_rad(side * FLIPPER_ANGLE_DEG)
		f.angle = f.rest_angle
		var dir := float(-side)
		var pts := PackedVector2Array([
			Vector2(0, -14), Vector2(dir * FLIPPER_LEN, -6),
			Vector2(dir * FLIPPER_LEN, 6), Vector2(0, 14),
		])
		if side == 1:
			pts.reverse()
		var body := AnimatableBody2D.new()
		body.sync_to_physics = true
		body.position = f.pivot
		body.rotation = f.angle
		body.physics_material_override = _mat(0.2, 0.3)
		var cp := CollisionPolygon2D.new()
		cp.polygon = pts
		body.add_child(cp)
		var vis := Polygon2D.new()
		vis.polygon = pts
		vis.color = Color(0.95, 0.95, 1.0)
		body.add_child(vis)
		add_child(body)
		f.body = body
		flippers.append(f)


func _build_enemies() -> void:
	for pos in [Vector2(240, 380), Vector2(480, 380), Vector2(360, 560)]:
		var e := Enemy.new()
		e.hp = ENEMY_HP
		var body := StaticBody2D.new()
		body.position = pos
		body.physics_material_override = _mat(0.9, 0.0)
		body.set_meta("enemy", enemies.size())
		var circle := CircleShape2D.new()
		circle.radius = ENEMY_RADIUS
		var cs := CollisionShape2D.new()
		cs.shape = circle
		body.add_child(cs)
		var vis := _circle_poly(ENEMY_RADIUS, Color(0.85, 0.25, 0.3))
		body.add_child(vis)
		var lbl := Label.new()
		lbl.add_theme_font_size_override("font_size", 22)
		lbl.size = Vector2(96, 30)
		lbl.position = Vector2(-48, -15)
		lbl.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		body.add_child(lbl)
		add_child(body)
		e.body = body
		e.shape = cs
		e.visual = vis
		e.label = lbl
		enemies.append(e)
		_refresh_enemy(e)


func _build_ball() -> void:
	ball = RigidBody2D.new()
	ball.continuous_cd = RigidBody2D.CCD_MODE_CAST_SHAPE
	ball.contact_monitor = true
	ball.max_contacts_reported = 4
	ball.can_sleep = false
	ball.gravity_scale = GRAVITY / 980.0  # Godot's default 2D gravity is 980 px/s^2
	ball.physics_material_override = _mat(0.5, 0.05)
	var circle := CircleShape2D.new()
	circle.radius = BALL_R
	var cs := CollisionShape2D.new()
	cs.shape = circle
	ball.add_child(cs)
	ball.add_child(_circle_poly(BALL_R, Color(1.0, 0.85, 0.35)))
	add_child(ball)
	ball.body_entered.connect(_on_ball_hit)


func _build_hud() -> void:
	var hud := CanvasLayer.new()
	add_child(hud)

	stats_label = Label.new()
	stats_label.position = Vector2(40, 36)
	stats_label.add_theme_font_size_override("font_size", 18)
	stats_label.modulate = Color(1, 1, 1, 0.8)
	hud.add_child(stats_label)

	stress_button = _small_button(hud, Vector2(540, 36), _toggle_stress)
	assist_button = _small_button(hud, Vector2(540, 96), _toggle_assist)
	_refresh_toggles()

	charge_bar = ColorRect.new()
	charge_bar.position = Vector2(30, HUD_TOP - 16)
	charge_bar.size = Vector2(0, 10)
	charge_bar.color = Color(1.0, 0.85, 0.35)
	hud.add_child(charge_bar)

	var defs := [
		["Vanguard", Color(0.3, 0.55, 0.95), 12.0, 40],
		["Arcanist", Color(0.65, 0.4, 0.9), 20.0, 90],
		["Ranger", Color(0.35, 0.8, 0.45), 30.0, 60],
	]
	for i in defs.size():
		var m := Member.new()
		m.name = defs[i][0]
		m.color = defs[i][1]
		m.need = defs[i][2]
		m.dmg = defs[i][3]
		var b := Button.new()
		b.position = Vector2(30 + i * 230, HUD_TOP + 15)
		b.size = Vector2(200, 130)
		b.add_theme_font_size_override("font_size", 22)
		b.modulate = m.color
		b.pressed.connect(_on_skill.bind(i))
		hud.add_child(b)
		m.button = b
		party.append(m)


func _small_button(parent: Node, pos: Vector2, cb: Callable) -> Button:
	var b := Button.new()
	b.position = pos
	b.size = Vector2(150, 50)
	b.add_theme_font_size_override("font_size", 18)
	b.pressed.connect(cb)
	parent.add_child(b)
	return b


# ---- simulation ---------------------------------------------------------

func _physics_process(delta: float) -> void:
	for f in flippers:
		_update_flipper(f, delta)
	_check_auto_flip()
	_check_ball_bounds()
	power_timer = maxf(0.0, power_timer - delta)
	if stress:
		stress_timer -= delta
		if stress_timer <= 0.0:
			stress_timer = STRESS_INTERVAL
			ball.linear_velocity = Vector2.from_angle(randf_range(0.0, TAU)) * STRESS_SPEED


func _update_flipper(f: Flipper, delta: float) -> void:
	var speed := absf(f.up_angle - f.rest_angle) / FLIP_TIME
	var prev := f.angle
	match f.state:
		ST_UP:
			f.angle = move_toward(f.angle, f.up_angle, speed * delta)
			if is_equal_approx(f.angle, f.up_angle):
				f.state = ST_HOLD
				f.timer = FLIP_HOLD
		ST_HOLD:
			f.timer -= delta
			if f.timer <= 0.0:
				f.state = ST_DOWN
		ST_DOWN:
			f.angle = move_toward(f.angle, f.rest_angle, speed * 0.4 * delta)
			if is_equal_approx(f.angle, f.rest_angle):
				f.state = ST_REST
				f.timer = FLIP_COOLDOWN
		_:
			f.timer -= delta
	f.omega = (f.angle - prev) / delta
	f.body.rotation = f.angle
	if assist and f.state == ST_UP:
		_flip_assist(f)


## Engine-independent backup: if the engine's kinematic contact under-delivers,
## give the ball at least the flipper's surface speed at the contact point.
## Toggle it off in the HUD to judge the raw engine.
func _flip_assist(f: Flipper) -> void:
	if not ball.get_colliding_bodies().has(f.body):
		return
	var r := ball.global_position - f.pivot
	var surface := Vector2(-f.omega * r.y, f.omega * r.x)
	if surface.length() < 1.0:
		return
	var n := surface.normalized()
	var along := ball.linear_velocity.dot(n)
	if along < surface.length():
		ball.linear_velocity += n * (surface.length() - along)


func _check_auto_flip() -> void:
	for f in flippers:
		if f.state != ST_REST or f.timer > 0.0:
			continue
		var d := ball.global_position - f.pivot
		if d.length() > AUTO_FLIP_RADIUS:
			continue
		if d.x * -f.side < -BALL_R:      # ball is behind the pivot, not over the blade
			continue
		if d.y < -110.0:                  # too far above
			continue
		if ball.linear_velocity.y < -150.0:  # already rising fast
			continue
		_flip(f)


func _flip(f: Flipper) -> void:
	if f.state == ST_REST or f.state == ST_DOWN:
		f.state = ST_UP


func _power_flip() -> void:
	var in_reach := false
	for f in flippers:
		_flip(f)
		if ball.global_position.distance_to(f.pivot) <= AUTO_FLIP_RADIUS:
			in_reach = true
	if in_reach:
		ball.linear_velocity = Vector2(randf_range(-0.25, 0.25), -1.0).normalized() * POWER_SPEED
		power_timer = POWER_DURATION


func _check_ball_bounds() -> void:
	var p := ball.global_position
	var escaped := p.x < 0.0 or p.x > W or p.y < 0.0 \
		or (p.y > 1030.0 and (p.x < 140.0 or p.x > 580.0))
	if escaped:
		tunnels += 1
		push_warning("TUNNEL at %s speed %d" % [p, ball.linear_velocity.length()])
		_respawn_ball()
	elif p.y > 1150.0:
		drains += 1
		combo = 0
		_respawn_ball()


func _respawn_ball() -> void:
	var pos := Vector2(360, 200)
	PhysicsServer2D.body_set_state(ball.get_rid(), PhysicsServer2D.BODY_STATE_TRANSFORM, Transform2D(0.0, pos))
	ball.linear_velocity = Vector2(randf_range(-300.0, 300.0), 0.0)
	ball.angular_velocity = 0.0


func _on_ball_hit(body: Node) -> void:
	if not body.has_meta("enemy"):
		return
	var e: Enemy = enemies[body.get_meta("enemy")]
	if e.hp <= 0:
		return
	hits += 1
	combo += 1
	best_combo = maxi(best_combo, combo)
	var mult := POWER_MULT if power_timer > 0.0 else 1.0
	_damage(e, int(round(BASE_DAMAGE * mult * (1.0 + combo / 50.0))))
	for m in party:
		m.gauge = minf(m.gauge + 1.0, m.need)
	var away := (ball.global_position - (body as Node2D).global_position).normalized()
	ball.apply_central_impulse(away * BUMPER_KICK * ball.mass)


func _damage(e: Enemy, amount: int) -> void:
	if e.hp <= 0:
		return
	e.hp -= amount
	e.visual.modulate = Color(2, 2, 2)
	create_tween().tween_property(e.visual, "modulate", Color.WHITE, 0.15)
	if e.hp <= 0:
		kills += 1
		e.respawn = RESPAWN_DELAY
		e.body.visible = false
		e.shape.set_deferred("disabled", true)
	_refresh_enemy(e)


func _refresh_enemy(e: Enemy) -> void:
	e.label.text = str(maxi(e.hp, 0))


func _on_skill(i: int) -> void:
	var m := party[i]
	if m.gauge < m.need:
		return
	m.gauge = 0.0
	for e in enemies:
		_damage(e, m.dmg)
	if m.name == "Ranger":
		power_timer = 3.0


# ---- input & HUD --------------------------------------------------------

func _unhandled_input(event: InputEvent) -> void:
	if not (event is InputEventScreenTouch):
		return
	var t := event as InputEventScreenTouch
	if t.pressed and t.position.y < HUD_TOP:
		charging = true
		charge = 0.0
	elif not t.pressed and charging:
		charging = false
		if charge >= 1.0:
			_power_flip()
		charge = 0.0


func _toggle_stress() -> void:
	stress = not stress
	stress_timer = 0.0
	_refresh_toggles()


func _toggle_assist() -> void:
	assist = not assist
	_refresh_toggles()


func _refresh_toggles() -> void:
	stress_button.text = "Stress: %s" % ("ON" if stress else "off")
	assist_button.text = "Assist: %s" % ("ON" if assist else "off")


func _process(delta: float) -> void:
	if charging:
		charge = minf(1.0, charge + delta / POWER_CHARGE_TIME)
	charge_bar.size.x = 660.0 * charge
	charge_bar.color = Color(1, 0.4, 0.2) if charge >= 1.0 else Color(1.0, 0.85, 0.35)

	for e in enemies:
		if e.hp <= 0:
			e.respawn -= delta
			if e.respawn <= 0.0:
				e.hp = ENEMY_HP
				e.body.visible = true
				e.shape.set_deferred("disabled", false)
				_refresh_enemy(e)

	for m in party:
		var pct := int(100.0 * m.gauge / m.need)
		m.button.text = "%s\n%s" % [m.name, "READY" if pct >= 100 else "%d%%" % pct]
		m.button.disabled = pct < 100

	var spd := ball.linear_velocity.length()
	max_speed = maxf(max_speed, spd)
	var phys_ms := Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0
	stats_label.text = "FPS %d   physics %.2f ms\nspeed %d (max %d)\nhits %d  combo %d (best %d)\nkills %d  drains %d\nTUNNELS %d%s" % [
		Engine.get_frames_per_second(), phys_ms, spd, max_speed,
		hits, combo, best_combo, kills, drains, tunnels,
		"   POWER" if power_timer > 0.0 else "",
	]

	log_timer -= delta
	if log_timer <= 0.0:
		log_timer = 10.0
		print("[proto] fps=%d phys_ms=%.2f hits=%d best_combo=%d drains=%d tunnels=%d max_speed=%d" % [
			Engine.get_frames_per_second(), phys_ms, hits, best_combo, drains, tunnels, max_speed])
