import { apiClient } from '@/lib/axios';

export interface PermissionDefinition {
  key: string;
  group: string;
  label: string;
}

export interface RoleDto {
  id: string;
  name: string;
  isSystem: boolean;
  userCount: number;
  permissions: string[];
}

export interface StaffUserDto {
  id: string;
  userName: string;
  email: string;
  phoneNumber?: string | null;
  status: 'ACTIVE' | 'LOCKED' | 'BANNED' | string;
  userType: string;
  roles: string[];
}

export const adminRbacApi = {
  getPermissions: async (): Promise<PermissionDefinition[]> => {
    const res = await apiClient.get<PermissionDefinition[]>('/admin/rbac/permissions');
    return res.data;
  },

  getRoles: async (): Promise<RoleDto[]> => {
    const res = await apiClient.get<RoleDto[]>('/admin/rbac/roles');
    return res.data;
  },

  createRole: async (payload: { name: string; permissions: string[] }): Promise<RoleDto> => {
    const res = await apiClient.post<RoleDto>('/admin/rbac/roles', payload);
    return res.data;
  },

  updateRole: async (
    roleId: string,
    payload: { name: string; permissions: string[] }
  ): Promise<RoleDto> => {
    const res = await apiClient.put<RoleDto>(`/admin/rbac/roles/${roleId}`, payload);
    return res.data;
  },

  deleteRole: async (roleId: string): Promise<void> => {
    await apiClient.delete(`/admin/rbac/roles/${roleId}`);
  },

  getStaff: async (): Promise<StaffUserDto[]> => {
    const res = await apiClient.get<StaffUserDto[]>('/admin/rbac/staff');
    return res.data;
  },

  createStaff: async (payload: {
    userName: string;
    email: string;
    password: string;
    phoneNumber?: string;
    role: string;
  }): Promise<StaffUserDto> => {
    const res = await apiClient.post<StaffUserDto>('/admin/rbac/staff', payload);
    return res.data;
  },

  updateStaff: async (
    userId: string,
    payload: {
      userName: string;
      email: string;
      phoneNumber?: string;
      role: string;
      newPassword?: string;
      status?: 'ACTIVE' | 'LOCKED' | 'BANNED';
    }
  ): Promise<StaffUserDto> => {
    const res = await apiClient.put<StaffUserDto>(`/admin/rbac/staff/${userId}`, payload);
    return res.data;
  },

  updateStaffRole: async (userId: string, role: string): Promise<StaffUserDto> => {
    const res = await apiClient.put<StaffUserDto>(`/admin/rbac/staff/${userId}/role`, { role });
    return res.data;
  },

  updateStaffStatus: async (
    userId: string,
    status: 'ACTIVE' | 'LOCKED' | 'BANNED'
  ): Promise<void> => {
    await apiClient.put(`/admin/rbac/staff/${userId}/status`, { status });
  },
};

