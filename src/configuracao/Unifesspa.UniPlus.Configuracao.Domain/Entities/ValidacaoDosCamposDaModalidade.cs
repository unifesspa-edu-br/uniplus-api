namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Valida os campos editáveis da modalidade.</summary>
public static class ValidacaoDosCamposDaModalidade
{
    public static Result ValidarCampos(DeclaracaoDaModalidade declaracao)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        string? nome = Normalizar(declaracao.Nome);
        FieldError?[] erros = [
            nome is null ? new("nome", new DomainError(ModalidadeErrorCodes.NomeObrigatorio, "O nome da modalidade é obrigatório.")) : Tamanho(nome, 200, "nome", ModalidadeErrorCodes.NomeTamanho, "Nome da modalidade"),
            Tamanho(Normalizar(declaracao.Descricao), 300, "descricao", ModalidadeErrorCodes.DescricaoTamanho, "Descrição da modalidade"),
            Tamanho(Normalizar(declaracao.BaseLegal), 500, "baseLegal", ModalidadeErrorCodes.BaseLegalTamanho, "Base legal da modalidade"),
        ];
        List<FieldError> recusas = [.. erros.OfType<FieldError>()];
        return recusas.Count == 0 ? Result.Success() : Result.ValidationFailure(recusas);
    }

    private static FieldError? Tamanho(string? valor, int maximo, string campo, string codigo, string rotulo) =>
        valor is { } texto && texto.Length > maximo
            ? new FieldError(campo, new DomainError(codigo, $"{rotulo} deve ter no máximo {maximo} caracteres.")) : null;

    private static string? Normalizar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
