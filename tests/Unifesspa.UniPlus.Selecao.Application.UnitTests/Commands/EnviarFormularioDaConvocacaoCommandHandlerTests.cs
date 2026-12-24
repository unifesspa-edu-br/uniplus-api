namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoRascunhoDaConvocacao;

public sealed class EnviarFormularioDaConvocacaoCommandHandlerTests
{
    private const string Grupo = "DEPENDENTES";

    private readonly CenarioDoEnvioDoFormulario _cenario = new();

    private CenarioDoRascunhoDaConvocacao Convocacao => _cenario.Convocacao;

    [Fact(DisplayName = "Com tudo errado, cada correção leva à recusa seguinte, na ordem das conferências, e nada se grava")]
    public async Task Handle_TudoErrado_RecusaNaOrdemDasConferencias()
    {
        TudoErrado();

        await RecusaAsync(InscricaoErrorCodes.InscricaoCancelada);
        Convocacao.Situacao = SituacaoInscricao.Enviada;
        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.ConvocacaoNaoEncontrada);
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.FormularioNaoEncontrado);
        Convocacao.FormularioPedido = Formulario;
        await ConferirRecusasDoEstadoLidoAsync();
        await RecusaAsync(FormularioProcessoErrorCodes.EnvioForaDoPrazo,
            InscricaoErrorCodes.DadoForaDoFormulario, InscricaoErrorCodes.ItemObrigatorioAusente);

        await NadaGravadoAsync();
    }

    [Fact(DisplayName = "O corpo que não se consegue ler sai junto com o prazo encerrado, que vem primeiro")]
    public async Task Handle_CorpoIlegivelForaDoPrazo_SomaAsRecusas()
    {
        Convocacao.Agora = Fim.AddDays(1);
        Convocacao.Recebido = new(Aceites: [new(null, null, null, null)]);

        IReadOnlyList<string> recusas = await CodigosAsync();

        recusas[0].Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        recusas.Should().HaveCountGreaterThan(1);
        await NadaGravadoAsync();
    }

    [Fact(DisplayName = "Duas pessoas com o mesmo identificador impedem avaliar, mas a recusa sai junto com a do prazo")]
    public async Task Handle_IdentificadorRepetidoForaDoPrazo_SomaAsRecusas()
    {
        CenarioDoEnvioDoFormulario cenario = new(CenarioComGrupo());
        cenario.Convocacao.Agora = Fim.AddDays(1);
        cenario.Convocacao.Recebido = new(Grupos: new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>
        {
            [Grupo] = [new("mae", new Dictionary<string, JsonElement>()), new("mae", new Dictionary<string, JsonElement>())],
        });

        (await cenario.EnviarAsync()).Errors.Select(static e => e.Error.Code).Distinct()
            .Should().Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo, InscricaoErrorCodes.GrupoIdDuplicado);
    }

    [Fact(DisplayName = "Trava o processo e o cadastro na banca, avança a revisão, grava o envio, vincula os documentos, registra o histórico deles e emite o comprovante, nesta ordem")]
    public async Task Handle_PedidoCorreto_GravaNaOrdem()
    {
        Result<EnvioRegistrado> enviado = await _cenario.EnviarAsync();

        enviado.IsSuccess.Should().BeTrue(enviado.Error?.Message);
        Received.InOrder(() =>
        {
            _ = Convocacao.Processos.TravarParaLeituraAsync(Convocacao.ProcessoId, Arg.Any<CancellationToken>());
            _ = Convocacao.Consultas.ObterDonoDaUltimaPorProcessoECpfAsync(Convocacao.ProcessoId, Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
            _ = _cenario.Avaliacoes.TravarDaInscricaoParaLeituraAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>());
            _ = Convocacao.Inscricoes.TentarAvancarRevisaoAsync(Convocacao.InscricaoId, Revisao, false, Arg.Any<CancellationToken>());
            GravacoesDoEnvio();
        });
    }

    private void GravacoesDoEnvio()
    {
        _ = _cenario.Comprovantes.ContarComprovantesDasConvocacoesAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>());
        _ = Convocacao.Preenchimentos.GravarEnvioAsync(Arg.Is<PreenchimentoDaConvocacao>(p => p.EnviadoEm == Convocacao.Agora
            && p.Conteudo.Preenchimento.Respostas[Dado].GetString() == "Pescadora"), Arg.Any<CancellationToken>());
        _ = _cenario.Vinculo.VincularAsync(Arg.Is<DocumentosDoEnvio>(d => d.PreenchimentoId == _cenario.Preenchimento
            && !d.Correcoes.RecebeCorrecao(Formulario)), Arg.Any<CancellationToken>());
        _ = _cenario.HistoricoDosDocumentos.RegistrarAsync(new AutoriaDoEnvio(Convocacao.InscricaoId, "conta-1", Convocacao.Agora),
            Arg.Any<IReadOnlyList<DocumentoDoComprovante>>(), Arg.Any<CancellationToken>());
        _ = _cenario.Comprovantes.AdicionarComprovanteAsync(
            Arg.Is<ComprovanteInscricao>(c => c.ConvocacaoId == Convocacao.ConvocacaoId), Arg.Any<CancellationToken>());
        _ = Convocacao.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Se o histórico dos documentos falha, o envio não é confirmado")]
    public async Task Handle_HistoricoFalha_NaoConfirma()
    {
        _cenario.HistoricoDosDocumentos.RegistrarAsync(default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("histórico"));

        await FluentActions.Awaiting(_cenario.EnviarAsync).Should().ThrowAsync<InvalidOperationException>().WithMessage("histórico");

        await _cenario.Comprovantes.DidNotReceiveWithAnyArgs().AdicionarComprovanteAsync(default!, default);
        await Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "O reenvio é aceito e devolve o número do comprovante contado entre os do formulário nesta convocação, com a revisão nova")]
    public async Task Handle_Reenvio_NumeroSeguinte()
    {
        Convocacao.EnviadoNesta = true;
        _cenario.Emitidos = [new(Guid.CreateVersion7(), Formulario, 7), new(Convocacao.ConvocacaoId, "OUTRO", 5), new(Convocacao.ConvocacaoId, Formulario, 2)];

        EnvioRegistrado enviado = (await _cenario.EnviarAsync()).Value!;

        enviado.Should().Be(new EnvioRegistrado(
            new RevisaoDoPreenchimentoDaConvocacao(Convocacao.InscricaoId, Revisao + 1, Convocacao.ConvocacaoId, Formulario), "000123", 3, Convocacao.Agora));
    }

    [Fact(DisplayName = "O formulário que outra convocação enviou não se envia por esta, e a recusa sai depois da do prazo e antes das respostas")]
    public async Task Handle_EnviadoEmOutraConvocacao_SomaAsRecusas()
    {
        Convocacao.JaEnviado = true;
        await RecusaAsync(PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao);
        Convocacao.Agora = Fim.AddDays(1);
        Convocacao.Recebido = new(Resposta("PERGUNTA_DESCONHECIDA", "x"));

        await RecusaAsync(FormularioProcessoErrorCodes.EnvioForaDoPrazo, PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao,
            InscricaoErrorCodes.DadoForaDoFormulario, InscricaoErrorCodes.ItemObrigatorioAusente);

        await NadaGravadoAsync();
    }

    [Fact(DisplayName = "O corpo que não se consegue ler sai junto com a recusa do envio feito por outra convocação")]
    public async Task Handle_CorpoIlegivelEEnviadoEmOutraConvocacao_SomaAsRecusas()
    {
        Convocacao.JaEnviado = true;
        Convocacao.Recebido = new(Aceites: [new(null, null, null, null)]);

        IReadOnlyList<string> recusas = await CodigosAsync();

        recusas[0].Should().Be(PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao);
        recusas.Should().HaveCountGreaterThan(1);
    }

    [Fact(DisplayName = "O envio confirmado, e cada reenvio, pede o encaminhamento da convocação às bancas")]
    public async Task Handle_EnvioConfirmado_PedeOEncaminhamento()
    {
        EncaminharConvocacaoAsBancas pedido = new(Convocacao.ProcessoId, Convocacao.InscricaoId, Convocacao.ConvocacaoId);

        (await _cenario.EnviarComMensagensAsync()).Mensagens.Should().Equal(pedido);
        Convocacao.EnviadoNesta = true;
        (await _cenario.EnviarComMensagensAsync()).Mensagens.Should().Equal(pedido);
    }

    [Fact(DisplayName = "O envio recusado ou que não se confirma não pede encaminhamento")]
    public async Task Handle_EnvioNaoConfirmado_NaoPedeEncaminhamento()
    {
        Convocacao.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());
        (await _cenario.EnviarComMensagensAsync()).Mensagens.Should().BeEmpty();

        Convocacao.Agora = Fim.AddDays(1);
        (await _cenario.EnviarComMensagensAsync()).Mensagens.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem perde a corrida pela revisão é recusado com conflito, sem gravar")]
    public async Task Handle_RevisaoAvancadaPorOutro_Conflito()
    {
        Convocacao.RevisaoAvanca = false;

        await RecusaAsync(InscricaoErrorCodes.ConflitoDeConcorrencia);

        await Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().GravarEnvioAsync(default!, default);
        Convocacao.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "O conflito ao confirmar vira recusa e descarta o que não se salvou")]
    public async Task Handle_ConflitoAoConfirmar_RecusaEDescarta()
    {
        Convocacao.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());

        await RecusaAsync(InscricaoErrorCodes.ConflitoDeConcorrencia);

        Convocacao.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "O termo exigido pelo formulário e não aceito recusa o envio")]
    public async Task Handle_TermoDoFormularioNaoAceito_Recusa()
    {
        CenarioDoEnvioDoFormulario cenario = new(FormularioDaInscricaoDeTeste.EnvelopeCom(
            new FormularioDaInscricaoDeTeste(Formulario, Obrigatorio: true, [Dado], ["VERACIDADE"])));

        (await cenario.EnviarAsync()).Errors.Should().ContainSingle(static e => e.Error.Code == InscricaoErrorCodes.TermoNaoAceito)
            .Which.Error.Message.Should().EndWith("é obrigatório e não foi aceito.");
    }

    private static EnvelopeReidratado CenarioComGrupo() => new CenarioDoEnvioNaConvocacao().VersaoLida;

    private void TudoErrado()
    {
        Convocacao.Situacao = SituacaoInscricao.Cancelada;
        Convocacao.ConvocacaoPedida = Guid.CreateVersion7();
        Convocacao.FormularioPedido = "OUTRO_FORMULARIO";
        Convocacao.Precondicao = PrecondicaoIfMatch.Ausente;
        Convocacao.Agora = Fim.AddDays(1);
        Convocacao.Recebido = new(Resposta("PERGUNTA_DESCONHECIDA", "x"));
    }

    private async Task ConferirRecusasDoEstadoLidoAsync()
    {
        await RecusaAsync(InscricaoErrorCodes.PrecondicaoRequerida);
        Convocacao.Precondicao = PrecondicaoIfMatch.DeTags(["\"desatualizado\""]);
        await RecusaAsync(InscricaoErrorCodes.PrecondicaoFalhou);
        Convocacao.Precondicao = Convocacao.PrecondicaoAtual;
    }

    private async Task<IReadOnlyList<string>> CodigosAsync() => [.. (await _cenario.EnviarAsync()).Errors.Select(static e => e.Error.Code)];

    private async Task RecusaAsync(params string[] codigos) => (await CodigosAsync()).Should().Equal(codigos);

    private async Task NadaGravadoAsync()
    {
        await Convocacao.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().GravarEnvioAsync(default!, default);
        await _cenario.Comprovantes.DidNotReceiveWithAnyArgs().AdicionarComprovanteAsync(default!, default);
        await Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
