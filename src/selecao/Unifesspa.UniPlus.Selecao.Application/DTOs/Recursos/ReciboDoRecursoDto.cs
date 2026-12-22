namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

/// <summary>O recibo da versão do recurso que o sistema recebeu.</summary>
public sealed record ReciboDoRecursoDto(
    Guid PrazoDeRecursoId,
    string NumeroInscricao,
    [property: Description("O número da versão recebida, a partir de 1; é o que o If-Match da próxima alteração informa.")] int Versao,
    DateTimeOffset ApresentadaEm,
    [property: Description("O código que confirma o conteúdo desta versão.")] string CodigoDeVerificacao);
