export interface AdminUser {
  id: string;
  email: string;
  userName?: string;
  phoneNumber?: string;
  status: string;
  userType: string;
  role: string;
  roles?: string[];
  permissions?: string[];
}

export interface AuthResponse {
  accessToken: string;
  expiresIn?: number;
}

export interface LoginPayload {
  email: string;
  password: string;
}

