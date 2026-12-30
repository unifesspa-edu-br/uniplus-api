namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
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

    [Fact(DisplayName = "Causas alteradas no definitivo não repetem o motivo anterior")]
    public async Task LerAsync_CausasAlteradas_NaoRepeteMotivo()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.Dados.NoCalculo, 3), c.Item.ItemDoEdital);
        ParecerVigenteDaClassificacao anterior = c.Dados.ParecerAnterior(c.Dados.Calculo, 7, ["2.1"]);
        Preparar(c, anterior, null);
        Result<DadosLidosDoDocumento> resultado = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        InscricaoNoDocumento inscricao = resultado.Value!.Dados.Inscricoes.Single(i => i.InscricaoId == anterior.Parecer.InscricaoId);
        inscricao.Motivo.Should().BeNull();
        ConteudoDoDocumentoDoResultado.Montar(resultado.Value.Dados).Classificacao.SelectMany(curso => curso.Linhas)
            .Single(linha => linha.Pessoa.NumeroInscricao == inscricao.NumeroInscricao).Eliminacao.Should().BeOfType<CausasDaEliminacaoNoCurso>();
    }

    [Fact(DisplayName = "Quem deixou de ser eliminado não recebe o motivo anterior")]
    public async Task LerAsync_DeixouDeSerEliminada_NaoRepeteMotivo()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        Guid[] pessoas = c.Dados.NoCalculo;
        (pessoas[0], pessoas[CenarioDoParecerDaClassificacao.Eliminada]) = (pessoas[CenarioDoParecerDaClassificacao.Eliminada], pessoas[0]);
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(pessoas), c.Item.ItemDoEdital);
        ParecerVigenteDaClassificacao anterior = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        Preparar(c, anterior, null);
        Result<DadosLidosDoDocumento> resultado = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        resultado.Value!.Dados.Inscricoes.Single(i => i.InscricaoId == anterior.Parecer.InscricaoId).Motivo.Should().BeNull();
    }

    [Fact(DisplayName = "PDF e planilha recebem o motivo repetido sem texto ou autoria do parecer")]
    public async Task Montar_MotivoRepetido_MesmoTextoSemDadosReservados()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        ParecerVigenteDaClassificacao anterior = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"], "texto reservado da banca");
        Preparar(c, anterior, null);
        Result<DadosLidosDoDocumento> lidos = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        DadosDaClassificacao dados = new(lidos.Value!, "Marabá", Guid.NewGuid(), NullLogger.Instance);
        IReadOnlyList<ArquivoAConverter> arquivos = dados.Montar(new Dictionary<Guid, string>(), OrigemDeTeste.Assinantes);
        ArquivoPdfAConverter pdf = arquivos.OfType<ArquivoPdfAConverter>().First(a => a.Anexo == AnexoDoResultado.Classificacao);
        ArquivoDePlanilhaAConverter planilha = arquivos.OfType<ArquivoDePlanilhaAConverter>().First(a => a.Anexo == AnexoDoResultado.Classificacao);
        string textoPdf = string.Join(" ", pdf.MontarTabelas().Secoes.SelectMany(s => s.Tabelas).SelectMany(t => t.Linhas).SelectMany(l => l));
        string textoPlanilha = string.Join(" ", planilha.Planilha.Linhas.SelectMany(l => l));
        textoPdf.Should().Contain("Condições do edital conferidas (itens do edital: 2.1)").And.NotContain("texto reservado da banca").And.NotContain("outra-conta");
        textoPlanilha.Should().Contain("Condições do edital conferidas (itens do edital: 2.1)").And.NotContain("texto reservado da banca").And.NotContain("outra-conta");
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

    [Fact(DisplayName = "Com pareceres próprios para todas as eliminadas não se lê o preliminar ilegível")]
    public async Task LerAsync_TodasComParecerProprio_NaoLePreliminar()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        ParecerVigenteDaClassificacao[] proprios = [.. Enumerable.Range(5, 4).Select(i => c.Dados.ParecerAnterior(definitivo, i, ["3.1"]))];
        c.Dados.Pareceres.ObterVigentesAsync(c.Item, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(proprios.ToDictionary(static parecer => parecer.Parecer.InscricaoId));
        c.Dados.TornarAPublicacaoIlegivel();
        Result<DadosLidosDoDocumento> resultado = await c.Leitura(definitivo).LerAsync(c.Item, definitivo, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await c.Dados.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default!, default);
    }

    [Fact(DisplayName = "A falha de leitura do preliminar é devolvida")]
    public async Task LerAsync_PreliminarIlegivel_DevolveFalha()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao definitivo = Definitivo(c);
        c.Dados.TornarAPublicacaoIlegivel();
        Result<MotivosRepetidos> esperado = await c.Servico.LerAsync(c.Item, definitivo, c.Versao, [.. definitivo.Inscricoes.Select(static i => i.InscricaoId)], CancellationToken.None);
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
