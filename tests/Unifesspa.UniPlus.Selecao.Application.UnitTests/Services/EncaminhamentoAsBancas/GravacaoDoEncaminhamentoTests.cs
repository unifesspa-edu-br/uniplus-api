namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class GravacaoDoEncaminhamentoTests
{
    [Fact(DisplayName = "Quem inclui o encaminhamento recebe a avaliação incluída com ele, antes da gravação")]
    public void Adicionar_DevolveAAvaliacaoIncluida()
    {
        CenarioDoEncaminhamento cenario = new();
        BancaDaEtapa entrevista = cenario.Banca("a", TipoDeBanca.Entrevista, "PPI");
        cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, entrevista));
        ConvocacaoView convocacao = cenario.Convocada("PPI");
        AnaliseDevida analise = new(Guid.CreateVersion7(), null, entrevista.Id, []);

        AvaliacaoDaConvocacao avaliacao = new GravacaoDoEncaminhamento(cenario.Encaminhamentos)
            .Adicionar(convocacao, analise, entrevista.Id, CenarioDoEncaminhamento.Agora);

        cenario.Encaminhamentos.Avaliacoes.Should().ContainSingle().Which.Should().BeSameAs(avaliacao);
        avaliacao.EncaminhamentoId.Should().Be(cenario.Encaminhamentos.Gravados.Single().Id);
    }
}
