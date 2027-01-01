namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDaListaDaChamada;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

public sealed class ConferenciaDoPedidoDaListaTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();

    [Fact]
    public async Task Conferir_EnvioAberto_DevolveRecusaDoEnvio()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.Chamadas.Agora = FimDoEnvio;
        Result<PedidoConferido> resultado = await ConferirAsync(chamada);
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(ResultadoDaChamadaErrorCodes.EnvioEmAberto);
    }

    [Fact]
    public async Task Conferir_AvaliacaoPendente_DevolveRecusaDaAvaliacao()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarNaBanca(chamada);
        Result<PedidoConferido> resultado = await ConferirAsync(chamada);
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(ResultadoDaChamadaErrorCodes.AvaliacaoPendente);
    }

    [Fact]
    public async Task Conferir_EncaminhamentoEAvaliacaoPendentes_DevolveAsDuasRecusasJuntas()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarSemBanca(chamada);
        _cenario.ConvocarNaBanca(chamada);
        Result<PedidoConferido> resultado = await ConferirAsync(chamada);
        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(
            [ResultadoDaChamadaErrorCodes.EncaminhamentoPendente, ResultadoDaChamadaErrorCodes.AvaliacaoPendente]);
    }

    [Fact]
    public async Task Conferir_QuemNaoEnviou_NaoContaComoAvaliacaoPendente()
    {
        CenarioDaListaDaChamada cenario = new();
        Result<PedidoConferido> resultado = await cenario.ConferirAsync();

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        PedidoConferido pedido = resultado.Value!;
        pedido.ProcessoId.Should().Be(cenario.ProcessoId);
        pedido.VersaoConfiguracaoId.Should().Be(cenario.Versao.Id);
        pedido.Fase.Should().Be(new UnidadeDaFase(cenario.Fase.Id, cenario.Fase.UnidadeResponsavel!.OrigemId));
        pedido.Item.Should().Be(cenario.Item);
        pedido.Origem.Should().Be(new ChamadaDeOrigem(cenario.Chamada.ChamadaId));
    }

    [Fact]
    public async Task Ler_QuemNaoEnviou_InformaIndeferidaNaDocumentalComMotivoESemAvaliacaoNasDemais()
    {
        CenarioDaListaDaChamada cenario = new();
        DocumentoDoResultado documento = await cenario.DocumentoAsync();
        Result<DadosDaOrigem> lidos = await cenario.LerAsync(documento);

        lidos.IsSuccess.Should().BeTrue(lidos.Error?.Message);
        TabelaDoDocumento tabela = cenario.Tabela(lidos.Value!);
        tabela.Cabecalhos.Should().Equal("Número de inscrição", "Análise documental", "Entrevista", "Correção de redações", "Motivo");
        tabela.Linhas.Single(linha => linha[0] == NumeroSemEnvio).Should().Equal(NumeroSemEnvio, "Indeferida", "Sem avaliação",
            "Sem avaliação", $"Análise documental: {DescricaoMotivoSemEnvio}");
    }

    [Fact]
    public async Task Conferir_JaPublicado_RecusaCorrecao()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.Chamadas.PublicarResultado(_cenario.Habilitacao, chamada);
        Result<PedidoConferido> resultado = await ConferirAsync(chamada);
        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(ResultadoDaChamadaErrorCodes.CorrecaoNaoDisponivel);
    }

    [Fact]
    public async Task Conferir_SemAcesso_RecusaSemLerInscricoes()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);
        Result<PedidoConferido> resultado = await ConferirAsync(chamada);
        resultado.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await _cenario.Chamadas.Convocacoes.DidNotReceive().DaChamadaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Conferir_FaseDaRotaDiferente_RecusaSemLerInscricoes()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        Result<PedidoConferido> resultado = await ConferirAsync(chamada, Guid.NewGuid());
        resultado.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await _cenario.Chamadas.Convocacoes.DidNotReceive().DaChamadaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private Task<Result<PedidoConferido>> ConferirAsync(ChamadaPublicadaView chamada, Guid? faseId = null)
    {
        CenarioDoResultadoDaChamada c = _cenario.Chamadas;
        ItemDaChamada item = new(c.Chamadas, c.Processos, c.Codecs, new RelogioFixo(c.Agora));
        AcessoAPublicacaoDaChamada acesso = new(item, _cenario.Fases, c.Verificador);
        LeituraDaListaDaChamada leitura = new(c.Localizacao(), c.ConferenciaDosImpedimentos(), null!, c.Vigentes, null!,
            c.Fusos, NullLogger<OrigemDaListaDaChamada>.Instance);
        ConferenciaDosAssinantesDoResultado assinantes = new(new LeituraDosAssinantesDaConfiguracao(null!, null!));
        ConferenciaDaSituacaoDaLista situacao = new(c.Vigentes, leitura, assinantes);
        IConferenciaDoPedido<PedirListaDaChamadaCommand> conferencia = new ConferenciaDoPedidoDaLista(
            acesso, c.Localizacao(), c.Ciclos, leitura, situacao);
        Guid fase = faseId ?? _cenario.Habilitacao.Id;
        return conferencia.ConferirAsync(new(c.ProcessoId, fase, chamada.ChamadaId, _cenario.ProdutoId), c.Agora, CancellationToken.None);
    }
}
