export interface LoginRequest {
  username: string;
  password: string;
  rememberMe?: boolean;
}
// src/app/contracts/auth/auth.models.ts
export interface LoginData {
  userId: string;
  username: string;
  email: string;
  roles: string[];
  profile: string;
  /** Missing while the code of the second step is not entered */
  token?: {
    accessToken: string;
    refreshToken: string;
    tokenType: string;
    expiresIn: number;
    expiresAt: string;
    refreshTokenExpiresAt: string;
    scope: string;
  } | null;
  /** Only with two-factor authentication: to be sent with the code */
  twoFactorToken?: string | null;
}
export interface TwoFactorLoginRequest {
  twoFactorToken: string;
  /** Of the authenticator app, or a recovery code */
  code: string;
}
export interface RefreshTokenRequest {
  refreshToken: string;
}
export interface RefreshTokenData {
  token: {
    accessToken: string;
    refreshToken: string;
    tokenType: string;
    expiresIn: number;
    expiresAt: string;
    refreshTokenExpiresAt: string;
    scope: string;
  };
}
export interface LogoutRequest {
  refreshToken: string;
}
export interface LogoutData {
  message: string;
}

export interface UpdatePasswordRequest {
  username: string;
  oldPassword: string;
  newPassword: string;
  /** Keeps this session signed in while the others are signed out */
  refreshToken?: string;
}
export interface UpdatePasswordData {
  message: string;
}

export interface UserInfoRequest {
  username: string;
}
export interface UserInfoData {
  username: string;
  email: string;
  roles: string[];
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ForgotPasswordData {
  message: string;
}

export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}

export interface ResetPasswordData {
  message: string;
}

export interface VerifyResetTokenRequest {
  token: string;
}

export interface VerifyResetTokenData {
  isValid: boolean;
  email?: string;
}

// Backward-compat (deprecated): old flat responses used before ApiResponse<T>
export interface LoginResponse {
  accessToken: string;
  refreshToken: string;
  roles: string[];
}
export interface RefreshTokenResponse {
  accessToken: string;
  refreshToken: string;
}
export interface LogoutResponse {
  message: string;
}
export interface UpdatePasswordResponse {
  message: string;
}
export interface UserInfoResponse {
  username: string;
  email: string;
  roles: string[];
}
