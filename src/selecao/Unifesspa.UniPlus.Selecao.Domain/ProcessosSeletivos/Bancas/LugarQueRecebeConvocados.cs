namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A fase, ou uma etapa dela, com banca que recebe convocados: quem passa por ela e as análises que ela faz.</summary>
/// <param name="FaseId">A fase.</param>
/// <param name="EtapaId">A etapa; nula quando o lugar é a própria fase.</param>
/// <param name="CondicaoDoPublico">Quem passa pelo lugar; nula, todos passam.</param>
/// <param name="FormulariosObrigatorios">Os formulários que a pessoa precisa enviar para ir às análises do lugar.</param>
/// <param name="Analises">Todas as análises do lugar; as de cada pessoa estão em <see cref="DaModalidade"/>.</param>
internal sealed record LugarQueRecebeConvocados(Guid FaseId, Guid? EtapaId, PredicadoDnf? CondicaoDoPublico,
    IReadOnlyList<CodigoDoFormulario> FormulariosObrigatorios, IReadOnlyList<AnaliseComBancas> Analises)
{
    /// <summary>A fase e as etapas dela, na ordem do edital; o lugar sem banca que receba convocados fica fora.</summary>
    internal static IReadOnlyList<LugarQueRecebeConvocados> Da(FaseCronograma fase, ConfiguracaoPublicada configuracao)
    {
        CodigoDoFormulario[] obrigatorios = [.. configuracao.Coleta.ObrigatoriosDaFase(fase.Id).Select(static formulario => formulario.Codigo)];

        return [.. AnaliseComBancas.Da(fase, configuracao)
            .Where(static analise => analise.Tipo.RecebeConvocados)
            .GroupBy(static analise => analise.EtapaId)
            .Select(doLugar => new LugarQueRecebeConvocados(
                fase.Id, doLugar.Key, CondicaoDoPublicoDa(doLugar.Key, configuracao), obrigatorios, [.. doLugar]))];
    }

    internal Ternario Recebe(IReadOnlyDictionary<string, DadoResolvido> dados) => CondicaoDoPublico?.Avaliar(dados) ?? Ternario.Verdadeiro;

    /// <param name="enviados">Os formulários enviados para a convocação; o envio feito para outra convocação não conta.</param>
    internal bool EnvioConcluido(IReadOnlySet<CodigoDoFormulario> enviados) => ConclusaoDaFase.Cumprida(FormulariosObrigatorios, enviados);

    /// <summary>
    /// As análises por que passa quem foi convocado na modalidade. Bancas do mesmo tipo e das mesmas categorias com modalidades
    /// diferentes repartem as pessoas: cada uma vai só à análise que atende a dela.
    /// </summary>
    internal AnalisesDaModalidade DaModalidade(string modalidade)
    {
        (TipoDeBancaCopiado Tipo, AnaliseComBancas? QueAtende)[] grupos =
        [
            .. GrupoDeCandidatosAtendidos.Agrupar([.. Analises.Select(static analise => (analise.Tipo.Codigo, analise.Categorias))])
                .Select(grupo => (Analises[grupo.Posicoes[0]].Tipo, grupo.Posicoes.Select(posicao => Analises[posicao]).FirstOrDefault(analise => analise.Atende(modalidade)))),
        ];
        return new([.. grupos.Select(static grupo => grupo.QueAtende).OfType<AnaliseComBancas>()],
            [.. grupos.Where(static grupo => grupo.QueAtende is null).Select(static grupo => grupo.Tipo)]);
    }

    private static PredicadoDnf? CondicaoDoPublicoDa(Guid? etapaId, ConfiguracaoPublicada configuracao) =>
        etapaId is { } id ? configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == id).CondicaoDoPublico : null;
}
