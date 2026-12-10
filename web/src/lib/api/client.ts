// web/src/lib/api/client.ts — one function per management endpoint the web app uses. No games, no layouts, no properties.
import { http, query } from './http';
import type * as T from './types';

export const api = {
  auth: {
    sendOtp: (email: string) => http.post<T.OtpSentResponse>('/v1/auth/otp', { email }),
    verifyOtp: (methodId: string, code: string) => http.post<T.SessionResponse>('/v1/auth/otp/verify', { methodId, code }),
    password: (email: string, password: string) => http.post<T.SessionResponse>('/v1/auth/password', { email, password }),
    signup: (email: string, password: string) => http.post<T.SessionResponse>('/v1/auth/password/signup', { email, password }),
    startReset: (email: string) => http.post<void>('/v1/auth/password/reset', { email }),
    completeReset: (token: string, password: string) => http.post<T.SessionResponse>('/v1/auth/password/reset/complete', { token, password }),
    refresh: (sessionJwt: string) => http.post<T.SessionResponse>('/v1/auth/session/refresh', { sessionJwt }),
    logout: () => http.del('/v1/auth/session'),
  },
  account: {
    get: () => http.get<T.AccountRow>('/v1/account'),
    rename: (name: string) => http.patch<T.AccountRow>('/v1/account', { name }),
    setUsername: (username: string | null) => http.put<T.AccountRow>('/v1/account/username', { username }),
    delete: () => http.del('/v1/account'),
  },
  assets: {
    list: (p: { limit?: number; after?: T.Guid; kind?: T.AssetKind }) => http.get<T.Page<T.AssetDto>>(`/v1/assets${query(p)}`),
    create: (r: T.CreateAssetRequest) => http.post<T.CreateAssetResponse>('/v1/assets', r),
    get: (id: T.Guid) => http.get<T.AssetDto>(`/v1/assets/${id}`),
    patch: (id: T.Guid, r: T.PatchAssetRequest) => http.patch<T.AssetDto>(`/v1/assets/${id}`, r),
    delete: (id: T.Guid) => http.del(`/v1/assets/${id}`),
    deleteMany: (assetIds: T.Guid[]) => http.post<T.BulkAssetsResponse>('/v1/assets/delete', { assetIds }),
    confirm: (id: T.Guid) => http.post<T.ConfirmResponse>(`/v1/assets/${id}/confirm`),
    download: (id: T.Guid) => http.get<T.DownloadResponse>(`/v1/assets/${id}/download`),
    getVolumes: (id: T.Guid) => http.get<T.TerrainVolume[]>(`/v1/assets/${id}/volumes`),
    putVolumes: (id: T.Guid, volumes: T.Volume[]) => http.put<T.TerrainVolume[]>(`/v1/assets/${id}/volumes`, volumes),
    /** A PNG or WebP of the mesh, rendered in the browser (`thumbnail/render.ts`). */
    putThumbnail: (id: T.Guid, image: Blob) => http.put<void>(`/v1/assets/${id}/thumbnail`, image),
  },
  offers: {
    players: () => http.get<T.PlayerDto[]>('/v1/offers/players'),
    create: (r: T.CreateOffersRequest) => http.post<T.CreateOffersResponse>('/v1/offers', r),
    sent: (p: { limit?: number; after?: T.Guid }) => http.get<T.Page<T.OfferDto>>(`/v1/offers/sent${query(p)}`),
    received: (p: { limit?: number; after?: T.Guid }) => http.get<T.Page<T.OfferDto>>(`/v1/offers/received${query(p)}`),
    count: () => http.get<{ open: number }>('/v1/offers/received/count'),
    download: (id: T.Guid, assetId: T.Guid) => http.get<T.DownloadResponse>(`/v1/offers/${id}/assets/${assetId}/download`),
    accept: (id: T.Guid, folderId: T.Guid | null) => http.post<T.AcceptOfferResponse>(`/v1/offers/${id}/accept`, { folderId }),
    decline: (id: T.Guid, block: boolean) => http.post<void>(`/v1/offers/${id}/decline`, { block }),
    withdraw: (id: T.Guid) => http.post<void>(`/v1/offers/${id}/withdraw`, {}),
    blocked: () => http.get<T.BlockedDto[]>('/v1/offers/blocked'),
    unblock: (accountId: T.Guid) => http.del(`/v1/offers/blocked/${accountId}`),
  },
  shared: {
    browse: (username: string) => http.get<T.SharedLibraryDto>(`/v1/shared/${encodeURIComponent(username)}`),
    download: (username: string, assetId: T.Guid) => http.get<T.DownloadResponse>(`/v1/shared/${encodeURIComponent(username)}/assets/${assetId}/download`),
    copy: (username: string, r: T.CopySharedRequest) => http.post<T.CopySharedResponse>(`/v1/shared/${encodeURIComponent(username)}/copy`, r),
  },
  folders: {
    list: () => http.get<T.FolderDto[]>('/v1/folders'),
    create: (r: T.FolderRequest) => http.post<T.FolderDto>('/v1/folders', r),
    createShared: () => http.post<T.FolderDto>('/v1/folders/shared', {}),
    patch: (id: T.Guid, r: T.FolderRequest) => http.patch<void>(`/v1/folders/${id}`, r),
    delete: (id: T.Guid) => http.del(`/v1/folders/${id}`),
    addAsset: (id: T.Guid, assetId: T.Guid) => http.put<void>(`/v1/folders/${id}/assets/${assetId}`),
    removeAsset: (id: T.Guid, assetId: T.Guid) => http.del(`/v1/folders/${id}/assets/${assetId}`),
    addAssets: (id: T.Guid, assetIds: T.Guid[]) => http.post<T.BulkAssetsResponse>(`/v1/folders/${id}/assets`, { assetIds }),
    removeAssets: (id: T.Guid, assetIds: T.Guid[]) => http.post<T.BulkAssetsResponse>(`/v1/folders/${id}/assets/remove`, { assetIds }),
  },
  armies: {
    import: (source: string) => http.post<T.Army>('/v1/armies/import', { source } satisfies T.ImportRequest),
    list: (p: { limit?: number; after?: T.Guid }) => http.get<T.Page<T.ArmySummary>>(`/v1/armies${query(p)}`),
    get: (id: T.Guid) => http.get<T.Army>(`/v1/armies/${id}`),
    patch: (id: T.Guid, r: T.PatchArmyRequest) => http.patch<T.Army>(`/v1/armies/${id}`, r),
    delete: (id: T.Guid) => http.del(`/v1/armies/${id}`),
    /** Moves one upgrade to another model of its unit; 422 with the reason when that model may not take it. */
    moveUpgrade: (id: T.Guid, upgradeId: T.Guid, toSlotId: T.Guid) => http.post<T.Army>(`/v1/armies/${id}/upgrades/${upgradeId}/move`, { toSlotId }),
    /** Every mesh on the account's slots, by unit and model name: the mesh picker's suggestions. */
    meshUses: () => http.get<T.ArmyMeshUse[]>('/v1/armies/meshes'),
  },
  client: {
    /** The newest published client build; a 404 before the first release. */
    latest: () => http.get<T.ClientRelease>('/v1/client/latest'),
  },
};
