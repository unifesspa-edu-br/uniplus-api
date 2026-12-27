namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class SituacaoDoEncaminhamentoDaChamadaTests
{
    [Fact]
    public async Task Decidir_BancaEscolhida_DevolveBancaEVersao()
    {
        CenarioSemBancaDedicada cenario = new(1, null);
        cenario.SemEnvio();
        DecisaoDoEncaminhamentoDaChamada decisao = await cenario.DecidirAsync();
        decisao.Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.Escolhida);
        decisao.Banca.Should().Be(cenario.Bancas[0].Id);
        decisao.Versao.Should().NotBeNull();
    }

    [Fact]
    public async Task Decidir_QuemAvaliouDesconhecido_AguardaERegistraMotivo()
    {
        CenarioSemBancaDedicada cenario = new(2, null);
        (await cenario.DecidirAsync()).Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.QuemAvaliouDesconhecido);
        await cenario.EncaminharAsync();
        cenario.Aguardar("falta saber quem avaliou a pessoa");
    }

    [Fact]
    public async Task Decidir_SemBancaApta_AguardaERegistraMotivo()
    {
        CenarioSemBancaDedicada cenario = new(1, BancaQueJulgaORecurso.OutraBancaDaAnalise);
        cenario.Parecer(0);
        (await cenario.DecidirAsync()).Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.SemBancaApta);
        await cenario.EncaminharAsync();
        cenario.Aguardar("nenhuma banca apta");
    }

    [Fact]
    public async Task Decidir_SemDestinoDefinido_AguardaERegistraMotivo()
    {
        CenarioSemBancaDedicada cenario = new(2, null);
        cenario.SemEnvio();
        (await cenario.DecidirAsync()).Situacao.Should().Be(SituacaoDoEncaminhamentoDaChamada.DestinoNaoDefinido);
        await cenario.EncaminharAsync();
        cenario.Aguardar("destino não definido");
    }

    [Fact]
    public void Aguarda_SituacaoEscolhida_Recusa()
    {
        Action criar = () => DecisaoDoEncaminhamentoDaChamada.Aguarda(SituacaoDoEncaminhamentoDaChamada.Escolhida);
        criar.Should().Throw<ArgumentException>();
    }
}
