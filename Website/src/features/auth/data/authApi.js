import axios from 'axios';

// لما core/api/apiClient.js يتكتب، استخدمه بدل الـ instance ده
const api = axios.create({ baseURL: import.meta.env.VITE_API_URL || '/api/v1' });

export const register = (body) => api.post('/auth/register', body).then((r) => r.data);
export const login = (body) => api.post('/auth/login', body).then((r) => r.data);
