namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoRascunhoDaConvocacao;

public sealed class SalvarRascunhoDaConvocacaoCommandHandlerTests
{
    private readonly CenarioDoRascunhoDaConvocacao _cenario = new();

    [Fact(DisplayName = "Com tudo errado, cada correção leva à recusa seguinte, na ordem das conferências, e nada se grava")]
    public async Task Handle_TudoErrado_RecusaNaOrdemDasConferencias()
    {
        TudoErrado();

        await RecusaAsync(InscricaoErrorCodes.InscricaoCancelada);
        _cenario.Situacao = SituacaoInscricao.Enviada;
        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada);
        _cenario.ConvocacaoPedida = _cenario.ConvocacaoId;
        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.FormularioNaoEncontrado);
        _cenario.FormularioPedido = Formulario;
        await ConferirRecusasDoEstadoLidoAsync();
        await RecusaAsync(FormularioProcessoErrorCodes.EnvioForaDoPrazo,
            PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio, InscricaoErrorCodes.DadoForaDoFormulario);

        await NadaGravadoAsync();
    }

    [Fact(DisplayName = "O corpo malformado impede avaliar as respostas, mas sai junto com o prazo encerrado e o formulário já enviado")]
    public async Task Handle_CorpoMalformadoForaDoPrazo_SomaAsRecusas()
    {
        PedidoCorreto();
        _cenario.Agora = Fim.AddDays(1);
        _cenario.JaEnviado = true;
        _cenario.Recebido = new(Aceites: [new(null, null, null, null)]);

        IReadOnlyList<string> recusas = await _cenario.RecusasAsync();

        recusas.Take(2).Should().Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo, PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio);
        recusas.Should().HaveCountGreaterThan(2);
        await NadaGravadoAsync();
    }

    [Fact(DisplayName = "O formulário que outra convocação já enviou não aceita rascunho nesta, e o que foi enviado não muda")]
    public async Task Handle_EnviadoEmOutraConvocacao_RecusaORascunho()
    {
        PedidoCorreto();
        _cenario.JaEnviado = true;

        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.RascunhoSoAntesDoEnvio);
        await NadaGravadoAsync();
    }

    [Fact(DisplayName = "O processo é travado antes de ler a inscrição e as versões com o período")]
    public async Task Handle_TravaOProcessoAntesDeLer()
    {
        await _cenario.RecusasAsync();

        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarParaLeituraAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Consultas.ObterDonoDaUltimaPorProcessoECpfAsync(_cenario.ProcessoId, Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
            _ = _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A revisão avança antes de gravar, e o formulário volta com o ETag novo")]
    public async Task Salvar_PedidoCorreto_AvancaAntesDeGravar()
    {
        PedidoCorreto();

        Result<FormularioDeUmaConvocacao> salvo = await _cenario.SalvarAsync();

        salvo.IsSuccess.Should().BeTrue(salvo.Error?.Message);
        salvo.Value!.Revisao.Revisao.Should().Be(Revisao + 1);
        Received.InOrder(() =>
        {
            _ = _cenario.Inscricoes.TentarAvancarRevisaoAsync(Arg.Any<Guid>(), Revisao, false, Arg.Any<CancellationToken>());
            _ = _cenario.Preenchimentos.GravarRascunhoAsync(
                Arg.Is<PreenchimentoDaConvocacao>(static p => p.Conteudo.Preenchimento.Respostas[Dado].GetString() == "Pescadora"), Arg.Any<CancellationToken>());
            _ = _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "Quem perde a corrida pela revisão é recusado com conflito, sem gravar")]
    public async Task Handle_RevisaoAvancadaPorOutro_Conflito()
    {
        PedidoCorreto();
        _cenario.RevisaoAvanca = false;

        await RecusaAsync(InscricaoErrorCodes.ConflitoDeConcorrencia);

        await _cenario.Preenchimentos.DidNotReceiveWithAnyArgs().GravarRascunhoAsync(default!, default);
    }

    [Fact(DisplayName = "A resposta do tipo errado sai uma vez só, com a recusa do tipo")]
    public async Task Handle_TipoErrado_NaoRepeteARecusa()
    {
        PedidoCorreto();
        _cenario.Recebido = new(Resposta(Dado, 10));

        await RecusaAsync(InscricaoErrorCodes.ValorForaDoTipo);
        await NadaGravadoAsync();
    }

    private void TudoErrado()
    {
        _cenario.Situacao = SituacaoInscricao.Cancelada;
        _cenario.FormularioPedido = "OUTRO_FORMULARIO";
        _cenario.Agora = Fim.AddDays(1);
        _cenario.JaEnviado = true;
        _cenario.Recebido = new(Resposta("PERGUNTA_DESCONHECIDA", "x"));
    }

    private async Task ConferirRecusasDoEstadoLidoAsync()
    {
        await RecusaAsync(InscricaoErrorCodes.PrecondicaoRequerida);
        _cenario.Precondicao = PrecondicaoIfMatch.DeTags(["\"desatualizado\""]);
        await RecusaAsync(InscricaoErrorCodes.PrecondicaoFalhou);
        _cenario.Precondicao = _cenario.PrecondicaoAtual;
    }

    private void PedidoCorreto()
    {
        _cenario.ConvocacaoPedida = _cenario.ConvocacaoId;
        _cenario.Precondicao = _cenario.PrecondicaoAtual;
        _cenario.Recebido = new(Resposta(Dado, "Pescadora"));
    }

    private async Task RecusaAsync(params string[] codigos) => (await _cenario.RecusasAsync()).Should().Equal(codigos);

    private async Task NadaGravadoAsync()
    {
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await _cenario.Preenchimentos.DidNotReceiveWithAnyArgs().GravarRascunhoAsync(default!, default);
    }
}
