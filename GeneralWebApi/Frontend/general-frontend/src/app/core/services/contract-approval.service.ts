// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/contract-approval.service.ts
import { Injectable } from '@angular/core';
import { Observable, map } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  ContractApproval,
  ContractApprovalStep,
  BackendContractApproval,
  SubmitApprovalRequest,
  ApprovalActionRequest,
  RejectionActionRequest,
} from 'app/contracts/contract-approvals/contract-approval.model';
import { ApiResponse } from 'app/contracts/common/api-response';
import { PagedResult } from 'app/contracts/contracts/contract.model';

@Injectable({
  providedIn: 'root',
})
export class ContractApprovalService extends BaseHttpService {
  private readonly endpoint = '/contracts';

  // Transform backend data format to frontend format
  private transformBackendApproval(
    backendApproval: BackendContractApproval
  ): ContractApproval {
    return {
      id: backendApproval.id,
      contractId: backendApproval.contractId,
      employeeId: backendApproval.employeeId,
      contractEmployeeName: backendApproval.employeeName || undefined,
      contractType: backendApproval.contractType || undefined,
      status: backendApproval.status as
        | 'Pending'
        | 'Approved'
        | 'Rejected'
        | 'Cancelled',
      comments: backendApproval.comments || null,
      requestedBy: backendApproval.requestedBy,
      requestedAt: backendApproval.requestedAt,
      approvedBy: backendApproval.approvedBy || null,
      approvedAt: backendApproval.approvedAt || null,
      rejectedBy: backendApproval.rejectedBy || null,
      rejectedAt: backendApproval.rejectedAt || null,
      rejectionReason: backendApproval.rejectionReason || null,
      currentApprovalLevel: backendApproval.currentApprovalLevel,
      maxApprovalLevel: backendApproval.maxApprovalLevel,
      approvalSteps: backendApproval.approvalSteps || [],
      contractStartDate: backendApproval.contractStartDate,
      contractEndDate: backendApproval.contractEndDate,
      requestedByName: backendApproval.requestedByName,
      canApprove: backendApproval.canApprove,
      canReject: backendApproval.canReject,
    };
  }

  // Get all approvals, filtered by status and employee name or contract type
  getApprovals(params?: {
    pageNumber?: number;
    pageSize?: number;
    searchTerm?: string;
    status?: string;
    contractType?: string;
  }): Observable<ApiResponse<ContractApproval[]>> {
    return this.getApprovalPage(`${this.endpoint}/approvals`, params);
  }

  // Number of approvals per status, for the same search and contract type
  getStatusCounts(params?: {
    searchTerm?: string;
    contractType?: string;
  }): Observable<Record<string, number>> {
    return this.get<Record<string, number>>(
      `${this.endpoint}/approvals/status-counts`,
      params
    );
  }

  // Get the approvals that are waiting for the current user
  getPendingApprovals(params?: {
    pageNumber?: number;
    pageSize?: number;
  }): Observable<ApiResponse<ContractApproval[]>> {
    return this.getApprovalPage(`${this.endpoint}/approvals/pending`, {
      pageNumber: params?.pageNumber || 1,
      pageSize: params?.pageSize || 100,
    });
  }

  private getApprovalPage(
    url: string,
    params?: Record<string, string | number | undefined>
  ): Observable<ApiResponse<ContractApproval[]>> {
    return this.get<ApiResponse<PagedResult<BackendContractApproval>>>(
      url,
      params,
      { extractData: false }
    ).pipe(
      map((response: ApiResponse<PagedResult<BackendContractApproval>>) => {
        if (!response.data) {
          throw new Error(response.message || 'Response data is missing');
        }
        return {
          ...response,
          data: response.data.items.map(approval =>
            this.transformBackendApproval(approval)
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

  // Submit contract for approval
  submitForApproval(
    contractId: number,
    request: SubmitApprovalRequest
  ): Observable<ContractApproval> {
    return this.post<BackendContractApproval>(
      `${this.endpoint}/${contractId}/submit-approval`,
      request
    ).pipe(
      map(backendApproval => this.transformBackendApproval(backendApproval))
    );
  }

  // Approve contract
  approve(
    approvalId: number,
    request: ApprovalActionRequest
  ): Observable<boolean> {
    return this.put<boolean>(
      `${this.endpoint}/approvals/${approvalId}/approve`,
      request
    );
  }

  // Reject contract
  reject(
    approvalId: number,
    request: RejectionActionRequest
  ): Observable<boolean> {
    return this.put<boolean>(
      `${this.endpoint}/approvals/${approvalId}/reject`,
      request
    );
  }

  // Get approval history for a contract
  getApprovalHistory(contractId: number): Observable<ContractApprovalStep[]> {
    return this.get<ContractApprovalStep[]>(
      `${this.endpoint}/${contractId}/approval-history`
    );
  }

  // Get approval by ID
  getApprovalById(approvalId: number): Observable<ContractApproval> {
    return this.get<BackendContractApproval>(
      `${this.endpoint}/approvals/${approvalId}`
    ).pipe(
      map(backendApproval => this.transformBackendApproval(backendApproval))
    );
  }
}
