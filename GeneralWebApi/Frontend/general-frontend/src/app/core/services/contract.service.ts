// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/contract.service.ts
import { Injectable } from '@angular/core';
import { Observable, map } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  Contract,
  CheckContractRequest,
  ContractFile,
  ContractTermIssue,
  BackendContract,
  PagedResult,
  CreateContractRequest,
  UpdateContractRequest,
} from 'app/contracts/contracts/contract.model';
import { ApiResponse } from 'app/contracts/common/api-response';

@Injectable({
  providedIn: 'root',
})
export class ContractService extends BaseHttpService {
  private readonly endpoint = '/contracts';

  // Transform backend data format to frontend format
  private transformBackendContract(backendContract: BackendContract): Contract {
    return {
      id: backendContract.id.toString(),
      employeeId: backendContract.employeeId,
      employeeName: backendContract.employeeName || null,
      departmentName: backendContract.departmentName,
      contractType: backendContract.contractType,
      startDate: backendContract.startDate,
      endDate: backendContract.endDate || null,
      status: backendContract.status,
      salary: backendContract.salary || null,
      notes: backendContract.notes,
      renewalReminderDate: backendContract.renewalReminderDate || null,
      collectiveAgreement: backendContract.collectiveAgreement,
      jobLevel: backendContract.jobLevel,
      probationLength: backendContract.probationLength,
      probationUnit: backendContract.probationUnit,
      fixedTermReason: backendContract.fixedTermReason,
      fixedTermReasonDetails: backendContract.fixedTermReasonDetails,
      isSeasonal: backendContract.isSeasonal,
      extensionCount: backendContract.extensionCount,
      createdAt: backendContract.createdAt,
      updatedAt: backendContract.updatedAt || null,
    };
  }

  // Get paginated list of contracts
  getContracts(params?: {
    pageNumber?: number;
    pageSize?: number;
    searchTerm?: string;
    employeeId?: number;
    contractType?: string;
    status?: string;
    sortBy?: string;
    sortDescending?: boolean;
  }): Observable<ApiResponse<Contract[]>> {
    return this.get<ApiResponse<PagedResult<BackendContract>>>(
      this.endpoint,
      params,
      { extractData: false } // Don't extract data, need to handle pagination
    ).pipe(
      map((response: ApiResponse<PagedResult<BackendContract>>) => {
        if (!response.data) {
          throw new Error(response.message || 'Response data is missing');
        }
        return {
          ...response,
          data: response.data.items.map((item: BackendContract) =>
            this.transformBackendContract(item)
          ),
          pagination: {
            totalItems: response.data.totalCount,
            currentPage: response.data.pageNumber,
            pageSize: response.data.pageSize,
            totalPages: response.data.totalPages,
          },
        };
      })
    );
  }

  // Get contract by ID
  getContractById(id: string): Observable<Contract> {
    return this.get<BackendContract>(`${this.endpoint}/${id}`).pipe(
      map(backendContract => this.transformBackendContract(backendContract))
    );
  }

  // Get contracts by employee ID
  getContractsByEmployee(employeeId: number): Observable<Contract[]> {
    return this.get<BackendContract[]>(
      `${this.endpoint}/employee/${employeeId}`
    ).pipe(
      map(backendContracts =>
        backendContracts.map(contract =>
          this.transformBackendContract(contract)
        )
      )
    );
  }

  // Create new contract
  createContract(contract: CreateContractRequest): Observable<Contract> {
    return this.post<BackendContract>(this.endpoint, contract).pipe(
      map(backendContract => this.transformBackendContract(backendContract))
    );
  }

  // Update contract
  updateContract(contract: UpdateContractRequest): Observable<Contract> {
    return this.put<BackendContract>(
      `${this.endpoint}/${contract.Id}`,
      contract
    ).pipe(
      map(backendContract => this.transformBackendContract(backendContract))
    );
  }

  // Delete contract
  deleteContract(id: string): Observable<void> {
    return this.delete<void>(`${this.endpoint}/${id}`);
  }

  // Get expiring contracts
  getExpiringContracts(daysFromNow = 30): Observable<Contract[]> {
    const params = { daysFromNow };
    return this.get<BackendContract[]>(
      `${this.endpoint}/expiring`,
      params
    ).pipe(
      map(backendContracts =>
        backendContracts.map(contract =>
          this.transformBackendContract(contract)
        )
      )
    );
  }

  // Get one page of the expired contracts, by default first the ones that ended first
  getExpiredContracts(params: {
    pageNumber: number;
    pageSize: number;
    sortBy?: string;
    sortDescending?: boolean;
  }): Observable<{ items: Contract[]; totalCount: number }> {
    return this.get<PagedResult<BackendContract>>(
      `${this.endpoint}/expired`,
      params
    ).pipe(
      map(({ items, totalCount }) => ({
        items: items.map(contract => this.transformBackendContract(contract)),
        totalCount,
      }))
    );
  }

  // Get contracts by status
  getContractsByStatus(status: string): Observable<Contract[]> {
    return this.get<BackendContract[]>(
      `${this.endpoint}/status/${status}`
    ).pipe(
      map(backendContracts =>
        backendContracts.map(contract =>
          this.transformBackendContract(contract)
        )
      )
    );
  }

  // Renew contract by ID
  renewContract(id: string): Observable<Contract> {
    return this.post<BackendContract>(`${this.endpoint}/${id}/renew`, {}).pipe(
      map(backendContract => this.transformBackendContract(backendContract))
    );
  }

  /** What the law has against the terms, before they are saved */
  checkTerms(terms: CheckContractRequest): Observable<ContractTermIssue[]> {
    return this.get<ContractTermIssue[]>(`${this.endpoint}/term-issues`, {
      ...terms,
    });
  }

  /** The same for a saved contract, as it is or as it would be when renewed */
  checkContract(id: string, renewed = false): Observable<ContractTermIssue[]> {
    return this.get<ContractTermIssue[]>(`${this.endpoint}/${id}/term-issues`, {
      renewed,
    });
  }

  getFiles(contractId: string): Observable<ContractFile[]> {
    return this.get<ContractFile[]>(`${this.endpoint}/${contractId}/files`);
  }

  /** As a blob, because the request needs the login token */
  downloadFile(contractId: string, fileId: number): Observable<Blob> {
    return this.http.get(
      this.buildUrl(`${this.endpoint}/${contractId}/files/${fileId}`),
      { responseType: 'blob' }
    );
  }

  addFile(contractId: string, file: File): Observable<ContractFile> {
    const formData = new FormData();
    formData.append('file', file);
    return this.post<ContractFile>(
      `${this.endpoint}/${contractId}/files`,
      formData
    );
  }

  deleteFile(contractId: string, fileId: number): Observable<unknown> {
    return this.delete(`${this.endpoint}/${contractId}/files/${fileId}`);
  }
}
