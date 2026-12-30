namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MotivoNoDocumentoDefinitivoTests
{
    [Fact(DisplayName = "O definitivo repete o motivo e os itens do preliminar")]
    public async Task LerAsync_MesmasCausas_RepeteMotivo()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        ParecerVigenteDaClassificacao anterior = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        Preparar(c, anterior, null);
        Result<DadosLidosDoDocumento> resultado = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        EliminacaoPorParecer? motivo = resultado.Value!.Dados.Inscricoes.Single(i => i.InscricaoId == anterior.Parecer.InscricaoId).Motivo;
        motivo!.Motivo.Should().Be("Condições do edital conferidas");
        motivo.ItensDescumpridos.Should().Equal("2.1");
    }

    [Fact(DisplayName = "O parecer próprio do definitivo prevalece")]
    public async Task LerAsync_ParecerProprio_PreservaMotivo()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        ParecerVigenteDaClassificacao anterior = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        ParecerVigenteDaClassificacao proprio = c.Dados.ParecerAnterior(definitivo, CenarioDoParecerDaClassificacao.Eliminada, ["3.1"]);
        Preparar(c, anterior, proprio);
        Result<DadosLidosDoDocumento> resultado = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        resultado.Value!.Dados.Inscricoes.Single(i => i.InscricaoId == anterior.Parecer.InscricaoId).Motivo!.ItensDescumpridos.Should().Equal("3.1");
    }

    [Fact(DisplayName = "Parecer preliminar não usado não altera o resumo")]
    public async Task LerAsync_ParecerPreliminarNaoUsado_MantemResumo()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        ParecerVigenteDaClassificacao proprio = c.Dados.ParecerAnterior(definitivo, CenarioDoParecerDaClassificacao.Eliminada, ["3.1"]);
        Preparar(c, c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]), proprio);
        Result<DadosLidosDoDocumento> primeiro = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        Preparar(c, c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.2"]), proprio);
        Result<DadosLidosDoDocumento> segundo = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        segundo.Value!.ResumoSemAssinantes.Should().Be(primeiro.Value!.ResumoSemAssinantes);
    }

    [Fact(DisplayName = "A falha de leitura do preliminar é devolvida")]
    public async Task LerAsync_PreliminarIlegivel_DevolveFalha()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        c.Dados.TornarAPublicacaoIlegivel();
        Result<MotivosRepetidos> esperado = await c.Servico.LerAsync(c.Item, definitivo, c.Versao, CancellationToken.None);
        Result<DadosLidosDoDocumento> resultado = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        resultado.Error.Should().BeEquivalentTo(esperado.Error);
        resultado.IsFailure.Should().BeTrue();
    }

    private static CalculoDaClassificacao Definitivo(CenarioDosMotivosDoPreliminar c) =>
        c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.Dados.NoCalculo, soPelaRedacao: 1), c.Item.ItemDoEdital);

    private static void Preparar(CenarioDosMotivosDoPreliminar c, ParecerVigenteDaClassificacao anterior, ParecerVigenteDaClassificacao? proprio)
    {
        c.Dados.Pareceres.ObterVigentesAsync(c.Dados.Calculo.OcorrenciaDoItem(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ParecerVigenteDaClassificacao> { [anterior.Parecer.InscricaoId] = anterior });
        c.Dados.Pareceres.ObterVigentesAsync(c.Item, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(proprio is null ? [] : new Dictionary<Guid, ParecerVigenteDaClassificacao> { [proprio.Parecer.InscricaoId] = proprio });
    }
}
