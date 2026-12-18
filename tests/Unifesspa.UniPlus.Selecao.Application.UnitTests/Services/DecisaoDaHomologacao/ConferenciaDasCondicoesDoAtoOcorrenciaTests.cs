namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ConferenciaDasCondicoesDoAtoOcorrenciaTests
{
    private readonly CenarioDaConferenciaDoAto _cenario = new();

    [Fact]
    public async Task ConferirAsync_FaseSemRegra_LancaExcecaoSemDadosDoPedido()
    {
        await _cenario.PrepararAsync(semRegra: true);
        Guid motivo = Guid.NewGuid();
        const string texto = "conteúdo reservado do pedido";
        Func<Task> acao = async () => await _cenario.ConferirAsync(motivo, texto: texto);
        InvalidOperationException excecao = (await acao.Should().ThrowAsync<InvalidOperationException>()).Which;
        excecao.Message.Should().NotContain(motivo.ToString()).And.NotContain(texto);
    }

    [Fact]
    public async Task ConferirAsync_ResultadoNaoDeclarado_RecusaSemCampo()
    {
        await _cenario.PrepararAsync(semResultado: true);
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Favoravel);
        _cenario.Disponibilizar(escolha);
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId);
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(HomologacaoDasInscricoesErrorCodes.ResultadoNaoDeclarado);
        resultado.Recusas[0].Field.Should().BeNull();
        resultado.Homologacao.Should().BeNull();
    }
    [Fact]
    public async Task ConferirAsync_FaseNaoEncontrada_RecusaSemCampo()
    {
        await _cenario.PrepararAsync();
        _cenario.UsarOutraFase();
        MotivoDeDecisaoDoProcesso escolha = _cenario.Escolha(SentidoDoMotivo.Favoravel);
        _cenario.Disponibilizar(escolha);
        CondicoesDoAto resultado = await _cenario.ConferirAsync(escolha.MotivoDeDecisaoOrigemId);
        resultado.Recusas.Select(r => r.Error.Code).Should().Equal(MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada);
        resultado.Recusas[0].Field.Should().BeNull();
    }
}
