namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

/// <summary>O recibo e se o pedido criou uma versão; o reenvio do mesmo conteúdo devolve o recibo que já existia.</summary>
public sealed record RecursoRecebidoDto(ReciboDoRecursoDto Recibo, bool Criado);
