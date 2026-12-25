namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

/// <summary>A lista de conferência que a unidade escolhe para uma análise.</summary>
/// <param name="ListaDeConferenciaId">Uma lista ativa do cadastro, sem item com condição; obrigatória.</param>
public sealed record EscolherListaDeConferenciaRequest(Guid? ListaDeConferenciaId);
