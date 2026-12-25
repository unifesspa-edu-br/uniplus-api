namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas em que uma só pessoa decide o recurso, num aviso só, para o administrador confirmar. Nunca impede a publicação.</summary>
internal static class AvisosDoRecursoDecididoPorUmaPessoa
{
    internal static IReadOnlyList<AvisoConformidade> Dos(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        IReadOnlySet<BancaDeclarada> avaliadorasQueJulgam = QuemJulgaORecurso.AvaliadorasQueJulgam(QuemJulgaORecurso.Itens(cronograma, etapas));
        bool UmaPessoaDecide(BancaDeclarada banca) =>
            banca.JulgaRecursoSemVotacao || (banca.SemVotacaoDoRecurso && avaliadorasQueJulgam.Contains(banca));

        string[] bancas =
        [
            .. cronograma.Fases.SelectMany(fase => fase.Bancas.Declaradas.Where(UmaPessoaDecide).Select(banca => $"'{banca.Citacao}' (fase {fase.Citacao})")),
            .. etapas.Etapas.SelectMany((etapa, posicao) => etapa.Bancas.Declaradas.Where(UmaPessoaDecide).Select(banca => $"'{banca.Citacao}' (etapa na posição {posicao + 1})")),
        ];

        return bancas.Length == 0 ? [] : [new(CodigosDeAvisoDeConformidade.RecursoDecididoPorUmaPessoa, DimensaoConformidade.Cronograma, Mensagem(bancas))];
    }

    private static string Mensagem(string[] bancas)
    {
        string aQuemCabe = bancas.Length == 1 ? "o recurso que couber à banca" : "cada recurso que couber às bancas";

        return $"Uma só pessoa decide, sem votação, {aQuemCabe} {ChecklistDeConformidade.JuntarLugares(bancas)}. Confirme que o edital prevê essa forma.";
    }
}
