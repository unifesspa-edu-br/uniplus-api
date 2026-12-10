namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Confere as diferenças aceitas na retificação.</summary>
public static class AlteracoesAceitasNaRetificacao
{
    private const string BlocoDasFases = "/cronograma/fases";
    private const string BlocoDasEtapas = "/etapas";
    private const string Inicio = "inicio";
    private const string Fim = "fim";

    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);

        return
        [
            .. alteracoes.Itens
                .Where(static alteracao => !Aceita(alteracao))
                .DistinctBy(static alteracao => alteracao.Ponteiro, StringComparer.Ordinal)
                .Select(static alteracao => new FieldError(alteracao.Ponteiro, Recusa(alteracao))),
        ];
    }

    private static bool Aceita(AlteracoesDoDocumento.Alteracao alteracao) =>
        (alteracao.Chave is not null && alteracao.Bloco is BlocoDasFases or BlocoDasEtapas
            && alteracao.Campo is Inicio or Fim)
        || ParteDaExigencia(alteracao)
        || alteracao.Ponteiro.StartsWith(AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao + "/", StringComparison.Ordinal)
        || alteracao.Ponteiro == AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao;

    private static bool ParteDaExigencia(AlteracoesDoDocumento.Alteracao alteracao) =>
        alteracao.Bloco == AlteracoesDoDocumento.PonteiroDasExigencias && alteracao.Chave is not null
        && alteracao.Tipo is TipoDaAlteracao.ParteIncluida or TipoDaAlteracao.ParteRetirada;

    private static DomainError Recusa(AlteracoesDoDocumento.Alteracao alteracao) => new(
        RetificacaoErrorCodes.AlteracaoAindaNaoAceita,
        alteracao.Campo is null
            ? "A retificação ainda não aceita incluir, retirar nem reordenar estas partes da configuração. São aceitas mudanças de prazos e inclusão e retirada de exigência de documento."
            : "A retificação ainda não aceita mudar este valor. São aceitas mudanças de prazos e inclusão e retirada de exigência de documento.");
}
