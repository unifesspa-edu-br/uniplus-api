namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Diz como o CPF aparece no cadastro que a banca abre: nos campos de CPF, só os dígitos, como o contrato declara; no valor de um dado
/// declarado ou comprovado, com a pontuação.
/// </summary>
internal static class CpfNoCadastro
{
    /// <summary>O valor de um dado, como «999.999.999-99»; nulo quando não foi informado ou não é um CPF válido.</summary>
    internal static string? ComoAparece(string? numero) => Cpf.Criar(numero) is { IsSuccess: true } cpf ? cpf.Value!.Formatado : null;

    /// <summary>O campo de CPF, com os onze dígitos; nulo nos mesmos casos.</summary>
    internal static string? NoCampo(string? numero) => Cpf.Criar(numero) is { IsSuccess: true } cpf ? cpf.Value!.Valor : null;
}
