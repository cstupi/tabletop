import type { Base, Placement, Point3, TableSize, TerrainPlacement, Yaw, ZoneLegs } from '../protocol/wire.generated';

export type { Base, Placement, Point3, TableSize, TerrainPlacement, Yaw };

/** A table point in inches. Answers also carry the wire Point2's `length`, which callers ignore. */
export interface XY { readonly x: number; readonly y: number }
export interface ModelBody { readonly base: Base; readonly height: number }
export interface PlacedModel { readonly body: ModelBody; readonly placement: Placement }
/** `home`: the height the model keeps to, landing on the open surface nearest it; absent, the highest. */
export interface HeldModel { readonly id: string; readonly at: PlacedModel; readonly to: XY; readonly home?: number }
/** Where a held model is drawn (0.5" over the highest top under it, beneath a deck beneath the deck) and where it lands. */
export interface HeldEnd { readonly id: string; readonly drawn: Point3; readonly lands: Point3 }
/** A charge's landing pull (Collision.Abut): the target's models, how near a landing must end to be drawn flush against one, and how far above
 *  or below a model's base the landing may rest for it (absent: any height). */
export interface Abutment { readonly models: readonly PlacedModel[]; readonly within: number; readonly vertical?: number }
/** A model of another unit, where it stands. */
export interface UnitBody { readonly unitId: string; readonly at: PlacedModel }
/** Geometry's LandGap: the distance a move's landings keep from other units, each held model's start (null off the table) in drag order, and how
 *  far from it in a straight line each may be moved to keep the gap, a jump the move offers it counted in. */
export interface LandGap { readonly within: number; readonly starts: readonly (PlacedModel | null)[]; readonly others: readonly UnitBody[]; readonly farthest?: readonly number[] }
export interface PieceEnd { readonly drawn: Point3; readonly lands: Point3 }
export type ContactKind = 'on_base' | 'crosses' | 'too_close' | 'in_impassable' | 'off_floor';
/** MoveUnits: the unit of each stationary model, in order (`of`), the mover's unit and the units held as bases (a charge's target); every other
 *  unit blocks a path as its perimeter (p.7: never through it; the 1" is held at the landing only). */
export interface MoveUnits { readonly of: readonly string[]; readonly own: string; readonly bases?: readonly string[] }
/** A model on the table (`at` set) or off it; proposed placements go in `contacts`' map. */
export interface ContactBody { readonly id: string; readonly unitId: string; readonly body: ModelBody; readonly at?: Placement }
export interface ContactMove {
  readonly allowance: number; readonly impassable: readonly string[]; readonly difficult: readonly string[]; readonly difficultCap?: number;
  /** MoveRegion.steepVolumeIds: difficult for a model that starts outside one (Movement.SteepEntering). */
  readonly steep?: readonly string[];
  /** MoveRegion.climb. */
  readonly climb?: number;
}
export interface ContactTerms {
  readonly separation?: number; readonly passesModels: boolean; readonly landing: boolean;
  readonly move?: ContactMove; readonly size?: TableSize; readonly unit?: number;
  /** The units a path reaches as their models' bases (a charge's target). */
  readonly bases?: readonly string[];
}
export interface Contact { readonly modelId: string; readonly kind: ContactKind; readonly unitId?: string }
export interface Nearest { readonly distance: number; readonly from: number; readonly to: number }
export interface Segment { readonly a: XY; readonly b: XY }
/** Which half of the unit coherency a model breaks: the chain (outside the largest chain) or the spread (in it, too far from another). */
export type CoherencyBreak = 'chain' | 'spread';
/** Coherency.Gaps: a model out of coherency (index into the request) and the one it is measured to, edge to edge, what that pair needs, and the
 *  two bases' closest points. */
export interface CoherencyGap {
  readonly model: number; readonly to: number; readonly break: CoherencyBreak; readonly distance: number; readonly needed: number;
  readonly onModel: XY; readonly onTo: XY;
}
/** Where a base leaves the ground on its one jump and where it lands (the C# MoveJump). */
export interface MoveJump { readonly from: XY; readonly to: XY }
/** One held model's move for `moveRoutes`: where it stands and where it is going, what comes off the allowance for it and the jump it took; `level`, the height it ends at. */
export interface RouteModel { readonly id: string; readonly start: PlacedModel; readonly to: XY; readonly slowed?: number; readonly jump?: MoveJump; readonly level?: number }
/** The paths of held models from a move Ask (MoveRegion): the Ask's volume ids and cap, the standing models (none when the Ask passes models) with their
 *  units (`units`) and the table; `capped`: the unit is held to the cap, each move by its shortest path. */
export interface RoutesRequest {
  readonly models: readonly RouteModel[]; readonly allowance: number; readonly impassable: readonly string[]; readonly difficult: readonly string[];
  readonly difficultCap?: number; readonly size: TableSize; readonly stationary: readonly PlacedModel[]; readonly steep?: readonly string[];
  readonly dangerous?: readonly string[]; readonly unstable?: readonly string[]; readonly unstableOver?: number; readonly capped?: boolean;
  readonly units?: MoveUnits;
  /** MoveRegion.climb. */
  readonly climb?: number;
}
/** One footprint of the base along its path (SweptPath): the centre, the base at the start's facing; whether it touches dangerous ground there. */
export interface PathFootprint { readonly at: XY; readonly dangerous: boolean; readonly height?: number }
/** A stretch of the walked length, from..to inches from the path's start, along which the base touches a dangerous volume (SweptPath). */
export interface PathStretch { readonly from: number; readonly to: number }
/** The path a move is measured along, its length, whether the base goes in or through difficult ground on it, the base's footprints along it and
 *  the volumes dangerous to the move its swept base enters or crosses (SweptPath.Of, Movement.VolumesOnPath: the server's test). `jump`: the point of the
 *  path its jump leaves from, the next where it lands; the length and the sweep leave that leg out. */
export interface RouteFound {
  readonly id: string; readonly points: readonly XY[]; readonly distance: number; readonly entersDifficult: boolean;
  readonly footprints: readonly PathFootprint[]; readonly dangerous: readonly string[]; readonly stretches: readonly PathStretch[];
  readonly jump?: number;
}
/** Standing.Measure's answer: the models in cover, and whether any is in difficult or dangerous ground. */
export interface StandingMeasure { readonly coverInside: number; readonly difficult: boolean; readonly dangerous: boolean }
/** The area in its bands, each as triangles (three points each): clear, only through difficult ground, only into ground dangerous to the move, and in an
 *  area that has the jumps in it, only by a jump. */
export interface MoveBands { readonly clear: readonly XY[]; readonly difficult: readonly XY[]; readonly dangerous: readonly XY[]; readonly jump?: readonly XY[] }
type Terrain = readonly TerrainPlacement[];

/** Tabletop.Geometry in the browser. Every call is synchronous once loaded; inches, table frame, Z up. */
export interface Geometry {
  /** Lifted held models in drag order (DragBodies.Models, lifted): `walls` are volume ids (wallsOf); `abut` a charge's pull (abutmentOf). */
  landModels(held: readonly HeldModel[], stationary: readonly PlacedModel[], walls: readonly string[], terrain: Terrain, abut?: Abutment, gap?: LandGap): HeldEnd[];
  /** A lifted setup piece held at `at` (its yaw included), cursor at `to` (DragBodies.Piece, lifted). */
  landPiece(terrain: Terrain, pieceId: string, at: Placement, to: XY): PieceEnd;
  /** A piece turned in place to `yaw`: where it stands, or the nearest spot clear of Impassable pieces, rested. */
  turnPiece(terrain: Terrain, pieceId: string, yaw: Yaw): Point3;
  modelSurfaces(model: PlacedModel, terrain: Terrain): number[];
  /** The open surface nearest `level`; omitted, the highest (the browser's drop). */
  restModel(model: PlacedModel, terrain: Terrain, level?: number): number;
  pieceSurfaces(terrain: Terrain, pieceId: string, at: Placement): number[];
  restPiece(terrain: Terrain, pieceId: string, at: Placement, level?: number): number;
  /** Each proposed model's first contact (Contacts.Of); a model with none is absent. */
  contacts(models: readonly ContactBody[], proposed: ReadonlyMap<string, Placement>, terrain: Terrain, terms: ContactTerms): Map<string, Contact>;
  overlapBases(a: PlacedModel, b: PlacedModel): boolean;
  edgeToEdge(a: PlacedModel, b: PlacedModel): number;
  bodyToBody(a: PlacedModel, b: PlacedModel): number;
  edgeToPoint(model: PlacedModel, point: XY): number;
  edgeToMarker(model: PlacedModel, centre: XY, diameter: number): number;
  /** The closest pair edge to edge, by index into `from` and `to`; null when either is empty. */
  nearestPair(from: readonly PlacedModel[], to: readonly PlacedModel[]): Nearest | null;
  /** The union outline of the rings at `range` from each model's base edge, or at `ranges[i]` from model i's when given (RangeOutline.Of). */
  rangeOutline(models: readonly PlacedModel[], range: number, ranges?: readonly number[]): Segment[];
  /** Coherency.Gaps: why each model of a unit is out of coherency at these distances; empty when it is in. */
  coherencyGaps(models: readonly PlacedModel[], chain: number, elevated: number, spread: number): CoherencyGap[];
  /** Clearance.Outline: the area a placed base's edge may not enter, `from[i]` grown by `over[i]`, less the area within `liftedWithin` of `lifted`. */
  clearanceOutline(from: readonly PlacedModel[], over: readonly number[], lifted?: readonly PlacedModel[], liftedWithin?: number): Segment[];
  /** Clearance.Breaks: the index into `from` the placed base comes within `over[i]` of, or -1 (none, or within `liftedWithin` of a lifted base). */
  clearanceBreaks(placed: PlacedModel, from: readonly PlacedModel[], over: readonly number[], lifted?: readonly PlacedModel[], liftedWithin?: number): number;
  /** `legs`: Side Battle's, from the game's Welcome; absent is ZoneLegs.Default. */
  zonePolygons(shape: string, size: TableSize, legs?: ZoneLegs): XY[][];
  zoneContains(shape: string, size: TableSize, point: XY, legs?: ZoneLegs): boolean;
  /** The whole base inside one of the zone's polygons (p.6 "fully within"); with `reach` over 0, every point of the base within `reach` of the zone
   *  (p.14 Scout "fully within 12” of their deployment zone", 3.6.0 p.15 9"). */
  zoneHoldsBase(shape: string, size: TableSize, model: PlacedModel, legs?: ZoneLegs, reach?: number): boolean;
  /** ZoneReach.Outline: the zone grown by `reach`, cut to the table, as outline segments. */
  zoneReachOutline(shape: string, size: TableSize, reach: number, legs?: ZoneLegs): Segment[];
  tableHoldsBase(size: TableSize, model: PlacedModel): boolean;
  /** Standing.Measure (terrain standing spec): how many models are in the cover volumes (whole base or centre), and whether any base touches a
   *  difficult volume or has its centre in a dangerous one; the ids name volumes of `terrain`. */
  standingMeasure(models: readonly PlacedModel[], cover: readonly string[], wholeBase: boolean, difficult: readonly string[], dangerous: readonly string[], terrain: Terrain): StandingMeasure;
  /** Containment.ExitYaw (p.7, p.15): a facing a disembarking model's position is legal at, or null; `impassable` are the volume ids the Ask names;
   *  `level`, the height it means to stand at (absent: the container's). */
  exitYaw(body: ModelBody, container: PlacedModel, within: number, at: XY, terrain: Terrain, impassable: readonly string[], size: TableSize, level?: number): Yaw | null;
  /** Each held model's path as the server measures it (Movement.Measured), with the jump it took. */
  moveRoutes(request: RoutesRequest, terrain: Terrain): RouteFound[];
  /** One facade method by name on a JSON request: the agreement test's door. */
  call(method: string, json: string): string;
}
