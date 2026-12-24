namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Junta às recusas do domínio a da versão do cadastro, que nenhuma outra dispensa.</summary>
internal static class RecusasDoAto
{
    internal static IReadOnlyList<FieldError> Juntar(IReadOnlyList<FieldError> doDominio, DomainError? daVersao) =>
        daVersao is null ? doDominio : [.. doDominio, new FieldError(null, daVersao)];
}
