namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca que deu o parecer, como a versão publicada a declara.</summary>
/// <param name="Tipo">O tipo da banca, com o nome que a versão copiou.</param>
/// <param name="Fase">A fase em que a banca atua.</param>
/// <param name="Lugar">A fase ou a etapa que declara a banca, onde se escolhem os motivos dela.</param>
internal sealed record BancaNaVersaoPublicada(TipoDeBancaCopiado Tipo, FaseCronograma Fase, LugarDaDecisao Lugar)
{
    public static BancaNaVersaoPublicada Achar(ConfiguracaoVigente versao, Guid bancaId) =>
        Achar(versao.Configuracao, versao.VersaoConfiguracaoId, bancaId);

    internal static BancaNaVersaoPublicada Achar(ConfiguracaoPublicada configuracao, Guid versaoId, Guid bancaId)
    {
        if (BancasResolvidasDaConfiguracao.Das(configuracao).Buscar(bancaId) is not { } banca)
        {
            throw DadoAusenteNaVersao.Erro(versaoId, "a banca do parecer");
        }

        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single(item => item.Id == banca.FaseId);

        return banca.EtapaId is { } etapaId ? DaEtapa(configuracao, fase, etapaId, bancaId) : DaFase(fase, bancaId);
    }

    private static BancaNaVersaoPublicada DaFase(FaseCronograma fase, Guid bancaId) =>
        new(fase.BancasRequeridas.First(item => item.Id == bancaId).Tipo, fase, LugarDaDecisao.DaFase(fase.TipoFaseOrigemId));

    private static BancaNaVersaoPublicada DaEtapa(ConfiguracaoPublicada configuracao, FaseCronograma fase, Guid etapaId, Guid bancaId) =>
        new(
            configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == etapaId).Bancas.First(item => item.Id == bancaId).Tipo,
            fase,
            LugarDaDecisao.DaEtapa(etapaId));
}
