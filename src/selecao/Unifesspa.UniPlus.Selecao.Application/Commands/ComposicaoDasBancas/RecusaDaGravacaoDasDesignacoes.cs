namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// A recusa de negócio que corresponde à falha da gravação: a alteração concorrente da banca e a gravação simultânea que o
/// banco recusa por exclusão, que volta com o mesmo código da regra que o domínio já confere.
/// </summary>
internal static class RecusaDaGravacaoDasDesignacoes
{
    private const string PessoaRepetida = "ex_designacoes_na_banca_pessoa_vigencia";
    private const string Presidencia = "ex_designacoes_na_banca_presidencia_vigencia";
    private const string Vice = "ex_designacoes_na_banca_vice_vigencia";
    private const string SubstituidaSobreposta = "ex_substituicoes_na_banca_periodo";
    private const string SubstitutaSobreposta = "ex_substituicoes_na_banca_substituta_periodo";

    /// <summary>A recusa da falha ao gravar designações, ou nulo quando a falha não é de negócio e deve propagar.</summary>
    internal static DomainError? Erro(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao)
        ? ComposicaoDaBancaErrors.ConflitoDeConcorrencia()
        : ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) switch
        {
            PessoaRepetida => ComposicaoDaBancaErrors.PessoaRepetidaNaComposicao(),
            Presidencia => ComposicaoDaBancaErrors.PresidenciaForaDoDeclarado(),
            Vice => ComposicaoDaBancaErrors.ViceForaDoDeclarado(),
            _ => null,
        };

    /// <summary>Como <see cref="Erro(Exception)"/>, e também a sobreposição de substituições da substituída ou da substituta.</summary>
    internal static DomainError? Erro(Exception excecao, (Guid Substituida, Guid Substituta) designacoes) =>
        Erro(excecao) ?? ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao) switch
        {
            SubstituidaSobreposta => ComposicaoDaBancaErrors.PeriodoSobreposto(designacoes.Substituida),
            SubstitutaSobreposta => ComposicaoDaBancaErrors.PeriodoSobreposto(designacoes.Substituta),
            _ => null,
        };
}
