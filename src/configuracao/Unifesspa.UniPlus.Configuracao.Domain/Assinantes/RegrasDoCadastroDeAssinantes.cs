namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

internal static class RegrasDoCadastroDeAssinantes
{
    internal const int NomeTamanhoMaximo = 200;

    internal static DomainError Erro(string codigo, string mensagem) => new(codigo, mensagem);

    internal static FieldError? RecusaDoNome(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            return new("nome", Erro(CadastroDeAssinantesErrorCodes.NomeObrigatorio, "O nome é obrigatório."));
        }

        return nome.Trim().Length > NomeTamanhoMaximo
            ? new("nome", Erro(CadastroDeAssinantesErrorCodes.NomeTamanho, $"O nome deve ter de 1 a {NomeTamanhoMaximo} caracteres."))
            : null;
    }

    internal static FieldError? RecusaDaUnidade(Guid unidadeId, string campo) =>
        unidadeId == Guid.Empty
            ? new(campo, Erro(CadastroDeAssinantesErrorCodes.UnidadeObrigatoria, "A unidade é obrigatória."))
            : null;

    internal static List<FieldError> RecusasDoCadastro(string? nome, Guid unidadeId) =>
        [.. new[] { RecusaDoNome(nome), RecusaDaUnidade(unidadeId, "unidadeId") }.OfType<FieldError>()];

    internal static IEnumerable<FieldError> RecusaSe(bool ocorre, string codigo, string mensagem) =>
        ocorre ? [new(null, Erro(codigo, mensagem))] : [];
}
