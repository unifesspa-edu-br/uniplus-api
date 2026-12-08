namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PlanoDosItensDoCongelamento(
    PlanoDoConjuntoBasico? Conjunto, PlanoDaRecopiaDoCatalogo Catalogo, PadroesDosArquivosAoCongelar Arquivos)
{
    internal static Result<PlanoDosItensDoCongelamento> Planejar(ConfiguracaoDeclarada configuracao, CopiasDoCongelamento copias)
    {
        PlanoDoConjuntoBasico? conjunto = PlanoDoConjuntoBasico.Planejar(configuracao, copias.ConjuntoBasico);
        IReadOnlySet<DadoColetado> ignorados = conjunto?.ItensSubstituidos ?? new HashSet<DadoColetado>();
        Result<PlanoDaRecopiaDoCatalogo> catalogo = RegrasDaColeta.PlanejarRecopia(configuracao, copias.CopiasDoCatalogo, copias.DadosJaColetados, ignorados);
        PadroesDosArquivosAoCongelar arquivos = PadroesDosArquivosAoCongelar.Planejar(configuracao.Exigencias.DocumentosExigidos, copias.PadroesDeArquivo);
        List<FieldError> recusas = [.. catalogo.Errors, .. RecusasDoConjunto(conjunto, copias)];
        if (recusas.Count > 0) return Result<PlanoDosItensDoCongelamento>.ValidationFailure(recusas);
        PlanoDaRecopiaDoCatalogo completo = CompletarCatalogo(catalogo.Value!, conjunto, copias);
        return Result<PlanoDosItensDoCongelamento>.Success(new(conjunto, completo, arquivos));
    }

    private static IEnumerable<FieldError> RecusasDoConjunto(PlanoDoConjuntoBasico? conjunto, CopiasDoCongelamento copias) =>
        conjunto is null ? [] :
        [
            .. conjunto.ConferirRemocoes(copias.DadosJaColetados),
            .. RegrasDaColeta.RecusasDasCopias(conjunto.Conjunto.Itens, copias.CopiasDoCatalogo, copias.DadosJaColetados).Select(r => r.Erro),
        ];

    private static PlanoDaRecopiaDoCatalogo CompletarCatalogo(PlanoDaRecopiaDoCatalogo catalogo, PlanoDoConjuntoBasico? conjunto, CopiasDoCongelamento copias)
    {
        IEnumerable<DadoColetado> itens = conjunto is null ? [] : conjunto.Atualizacoes.Select(a => a.Existente).Concat(conjunto.Mudanca.Campos.Entram);
        return new([.. catalogo.Itens, .. itens.Where(i => copias.CopiasDoCatalogo.ContainsKey(i.DadoCodigo))
            .Select(i => (i, copias.CopiasDoCatalogo[i.DadoCodigo], copias.DadosJaColetados.Contains(i.DadoCodigo)))]);
    }

    internal void Aplicar(Action<MudancaDaConfiguracao> aplicarMudanca)
    {
        if (Conjunto is not null)
        {
            Conjunto.Aplicar();
            aplicarMudanca(Conjunto.Mudanca);
        }
        Catalogo.Aplicar();
        Arquivos.Aplicar();
    }
}
