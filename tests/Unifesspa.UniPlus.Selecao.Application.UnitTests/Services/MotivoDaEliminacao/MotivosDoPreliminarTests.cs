namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.MotivoDaEliminacao;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.MotivoDaEliminacao;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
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
        CalculoDaClassificacao definitivo = c.Dados.NovoCalculo(ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(c.Dados.Pessoas, 1));
        (await c.LerAsync(definitivo)).Value!.Inscricoes.Should().BeEmpty();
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
