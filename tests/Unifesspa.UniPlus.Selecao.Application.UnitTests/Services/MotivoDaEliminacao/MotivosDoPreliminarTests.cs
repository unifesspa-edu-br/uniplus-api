namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MotivoDaEliminacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class MotivosDoPreliminarTests
{
    [Fact(DisplayName = "As mesmas causas repetem o motivo e os itens do preliminar")]
    public async Task LerAsync_MesmasCausas_RepeteMotivoEItens()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        ParecerVigenteDaClassificacao parecer = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        c.Dados.ComVigentes(parecer);
        Result<MotivosRepetidos> resposta = await c.LerAsync();
        resposta.Value!.Inscricoes[parecer.Parecer.InscricaoId].ParecerId.Should().Be(parecer.Parecer.Id);
        resposta.Value.Inscricoes[parecer.Parecer.InscricaoId].EliminacaoPorParecer.Motivo.Should().Be("Condições do edital conferidas");
        resposta.Value.Inscricoes[parecer.Parecer.InscricaoId].EliminacaoPorParecer.ItensDescumpridos.Should().Equal("2.1");
        resposta.Value.VersaoConfiguracaoId.Should().Be(c.Dados.Calculo.VersaoConfiguracaoId);
    }

    [Fact(DisplayName = "Preliminares no mesmo instante usam a ordem de registro")]
    public async Task MaisRecente_MesmoInstante_UsaMaiorOrdemDeRegistro()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        AtoDoProcesso primeiro = c.Ato.ComOrdem(1);
        IdentidadeDoItemDoEdital outroItem = IdentidadeDoItemDoEdital.DaFase(Guid.CreateVersion7(), "RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar);
        AtoDoProcesso ultimo = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.CreateVersion7(), c.Dados.ProcessoId,
            "RESULTADO_CLASSIFICACAO", "Resultado", "2/2027", new DateOnly(2027, 1, 20), "Diretor", "ceps", "ps-ficticio-2027",
            Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(
                outroItem, 1)), primeiro.PublicadoEm).Value!.ComOrdem(2);
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De([primeiro, ultimo]), []);
        AtoDoProcesso vigente1 = ciclos.AtoVigenteDe(OcorrenciaDaPublicacao.DoItem(c.Dados.Calculo.ItemDoEdital))!;
        AtoDoProcesso vigente2 = ciclos.AtoVigenteDe(OcorrenciaDaPublicacao.DoItem(outroItem.Chave))!;
        PreliminarDeOrigem.MaisRecente([vigente1, vigente2]).Should().BeSameAs(ultimo);
    }

    [Fact(DisplayName = "Depois da retificação vale o motivo do preliminar novo")]
    public async Task LerAsync_NovoCiclo_UsaParecerDoPreliminarVigente()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao novo = c.PublicarNovoPreliminar();
        ParecerVigenteDaClassificacao antigo = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        ParecerVigenteDaClassificacao atual = c.Dados.ParecerAnterior(novo, CenarioDoParecerDaClassificacao.Eliminada, ["2.2"]);
        c.Dados.Pareceres.ObterVigentesAsync(c.Dados.Calculo.OcorrenciaDoItem(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ParecerVigenteDaClassificacao> { [antigo.Parecer.InscricaoId] = antigo });
        c.Dados.Pareceres.ObterVigentesAsync(novo.OcorrenciaDoItem(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ParecerVigenteDaClassificacao> { [atual.Parecer.InscricaoId] = atual });
        Result<MotivosRepetidos> resposta = await c.LerAsync();
        resposta.Value!.Inscricoes[atual.Parecer.InscricaoId].ParecerId.Should().Be(atual.Parecer.Id);
        resposta.Value.Inscricoes[atual.Parecer.InscricaoId].EliminacaoPorParecer.ItensDescumpridos.Should().Equal("2.2");
    }

    [Fact(DisplayName = "Um parecer que não vale para o cálculo publicado não se repete")]
    public async Task LerAsync_ParecerDeOutroCalculo_NaoRepete()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        CalculoDaClassificacao outro = c.Dados.NovoCalculo(Unifesspa.UniPlus.Testes.Compartilhado.ResultadosDaClassificacaoDeTeste
            .ComMaisEliminadas(c.Dados.NoCalculo, soPelaRedacao: 1));
        c.Dados.ComVigentes(c.Dados.ParecerAnterior(outro, CenarioDoParecerDaClassificacao.Eliminada));
        (await c.LerAsync()).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Uma causa diferente não repete o motivo anterior")]
    public async Task LerAsync_CausaDiferente_NaoRepete()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        const int pessoa = 7;
        c.Dados.ComVigentes(c.Dados.ParecerAnterior(c.Dados.Calculo, pessoa));
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.Dados.NoCalculo, 3));
        (await c.LerAsync(definitivo)).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Uma eliminação nova não repete um motivo do preliminar")]
    public async Task LerAsync_EliminacaoNova_NaoRepete()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        Guid nova = c.Dados.Pessoas[0];
        Guid mantida = c.Dados.Pessoas[CenarioDoParecerDaClassificacao.Eliminada];
        Guid[] pessoas = [c.Dados.Pessoas[6], .. c.Dados.Pessoas[1..6], nova, .. c.Dados.Pessoas[7..9]];
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(pessoas, 1));
        SituacaoDaPessoaNoCalculo novaNoPreliminar = SituacaoDaPessoaNoCalculo.DasPessoas(c.Dados.Calculo, [nova]).Single();
        SituacaoDaPessoaNoCalculo novaNoDefinitivo = SituacaoDaPessoaNoCalculo.DasPessoas(definitivo, [nova]).Single();
        SituacaoDaPessoaNoCalculo mantidaNoPreliminar = SituacaoDaPessoaNoCalculo.DasPessoas(c.Dados.Calculo, [mantida]).Single();
        SituacaoDaPessoaNoCalculo mantidaNoDefinitivo = SituacaoDaPessoaNoCalculo.DasPessoas(definitivo, [mantida]).Single();
        novaNoPreliminar.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        novaNoDefinitivo.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        mantidaNoPreliminar.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        mantidaNoDefinitivo.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        mantidaNoPreliminar.Causas.Should().BeEquivalentTo(mantidaNoDefinitivo.Causas);
        ParecerVigenteDaClassificacao favoravel = c.Dados.ParecerAnterior(c.Dados.Calculo, 0);
        ParecerVigenteDaClassificacao desfavoravel = c.Dados.ParecerAnterior(c.Dados.Calculo, CenarioDoParecerDaClassificacao.Eliminada, ["2.1"]);
        favoravel.Parecer.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
        desfavoravel.Parecer.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        c.Dados.ComVigentes(favoravel, desfavoravel);
        Result<MotivosRepetidos> resposta = await c.LerAsync(definitivo);
        resposta.Value!.Inscricoes.Keys.Should().Equal(mantida);
        resposta.Value.Inscricoes[mantida].ParecerId.Should().Be(desfavoravel.Parecer.Id);
        resposta.Value.Inscricoes[mantida].EliminacaoPorParecer.ItensDescumpridos.Should().Equal("2.1");
    }

    [Fact(DisplayName = "Sem publicação do preliminar nenhum motivo se repete")]
    public async Task LerAsync_SemPublicacao_NaoRepete()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        c.Atos.ListarDoProcessoAsync(c.Dados.ProcessoId, Arg.Any<CancellationToken>()).Returns(Array.Empty<AtoDoProcesso>());
        (await c.LerAsync()).Value!.Inscricoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem cálculo ligado ao ato nenhum motivo se repete")]
    public async Task LerAsync_SemCalculoPublicado_NaoRepete()
    {
        CenarioDosMotivosDoPreliminar c = await CenarioDosMotivosDoPreliminar.CriarAsync();
        c.Publicacoes.ObterDoAtoAsync(c.Ato.Id, Arg.Any<CancellationToken>()).Returns((PublicacaoDoCalculo?)null);
        (await c.LerAsync()).Value!.Inscricoes.Should().BeEmpty();
    }

}
