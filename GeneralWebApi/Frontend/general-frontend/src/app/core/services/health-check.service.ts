// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/health-check.service.ts
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';

/**
 * Health check response interfaces
 */
export interface CacheHealth {
  status: string;
  available: boolean;
  testResult?: string;
  performance?: {
    setOperationMs: number;
    getOperationMs: number;
    removeOperationMs: number;
    totalMs: number;
  };
  error?: string;
  message?: string;
  fallbackEnabled?: boolean;
  timestamp: string;
}

export interface DatabaseTableSize {
  tableName: string;
  rowCount: number;
  totalSizeMB: number;
  usedSizeMB: number;
  dataSizeMB: number;
}

export interface DatabaseStatistics {
  tableCount: number;
  totalSizeMB: number;
  dataSizeMB: number;
  logSizeMB: number;
  totalRowCount: number;
  largestTables: DatabaseTableSize[];
  error?: string;
}

/**
 * RabbitMQ / MassTransit health from GET /health (services.messaging)
 */
export interface MessagingHealth {
  status: string;
  enabled: boolean;
  brokerReachable?: boolean | null;
  host?: string | null;
  port?: number | null;
  responseTimeMs?: number | null;
  message?: string | null;
  error?: string | null;
  timestamp: string;
}

export interface DatabaseHealth {
  status: string;
  available: boolean;
  connection?: {
    status: string;
    responseTime: number;
    userCount: number;
  };
  statistics?: DatabaseStatistics;
  error?: string;
  timestamp: string;
}

export interface SystemHealth {
  status: string;
  timestamp: string;
  services: {
    cache: CacheHealth;
    database: DatabaseHealth;
    messaging?: MessagingHealth;
    refreshTokens?: any;
    userSessions?: any;
  };
  error?: string;
}

/**
 * Service addresses and the running application, from GET /health/details
 */
export interface HealthDetails {
  addresses: {
    database: string;
    cache: string;
    messaging: string;
  };
  application: {
    version: string | null;
    environment: string;
    startedAt: string;
    serverTime: string;
  };
  resources: {
    cpuPercent: number;
    memoryMB: number;
    databaseConnections: number | null; // Null: not allowed to count them
    maxDatabaseConnections: number;
    cachedKeys: number | null; // Null: cache not available
  };
}

/**
 * Health Check Service
 * Handles all health check related API calls
 */
@Injectable({
  providedIn: 'root',
})
export class HealthCheckService extends BaseHttpService {
  protected endpoint = '/health';

  /**
   * Get overall system health
   * Note: Health endpoints return data directly, not wrapped in ApiResponse
   */
  getSystemHealth(): Observable<SystemHealth> {
    return this.get<SystemHealth>(this.endpoint, undefined, {
      extractData: false,
    });
  }

  /**
   * Get addresses, application and resources — requires ManagerOrAdmin
   */
  getDetails(): Observable<HealthDetails> {
    return this.get<HealthDetails>(`${this.endpoint}/details`, undefined, {
      extractData: false,
    });
  }

  /**
   * Get cache health status
   * Note: Health endpoints return data directly, not wrapped in ApiResponse
   */
  getCacheHealth(): Observable<CacheHealth> {
    return this.get<CacheHealth>(`${this.endpoint}/cache`, undefined, {
      extractData: false,
    });
  }

  /**
   * Get database health status
   * Note: Health endpoints return data directly, not wrapped in ApiResponse
   */
  getDatabaseHealth(): Observable<DatabaseHealth> {
    return this.get<DatabaseHealth>(`${this.endpoint}/database`, undefined, {
      extractData: false,
    });
  }

  /**
   * Get messaging (RabbitMQ) health — requires ManagerOrAdmin
   */
  getMessagingHealth(): Observable<MessagingHealth> {
    return this.get<MessagingHealth>(`${this.endpoint}/messaging`, undefined, {
      extractData: false,
    });
  }

  /**
   * Recover cache connection
   * Note: Health endpoints return data directly, not wrapped in ApiResponse
   */
  recoverCache(): Observable<{
    status: string;
    timestamp: string;
    cacheAvailable: boolean;
  }> {
    return this.post<{
      status: string;
      timestamp: string;
      cacheAvailable: boolean;
    }>(`${this.endpoint}/cache/recover`, {}, { extractData: false });
  }
}
