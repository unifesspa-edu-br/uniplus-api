namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using static CenarioDoRascunhoDaConvocacao;

/// <summary>Confirmar e remover o arquivo de um formulário de convocação.</summary>
public sealed class ArquivoDoFormularioDaConvocacaoCommandHandlerTests
{
    private static readonly (string?, string) Prazo = (null, FormularioProcessoErrorCodes.EnvioForaDoPrazo);

    private readonly CenarioDoEnvioNaConvocacao _cenario = new();

    [Fact(DisplayName = "Na confirmação, o prazo se soma ao que o arquivo tem de errado, e cada correção leva à seguinte")]
    public async Task Confirmar_TudoErrado_SomaAsRecusas()
    {
        ArquivoDaApresentacao vencido = _cenario.ArquivoPendente();
        _cenario.Convocacao.Agora = Fim.AddDays(1);

        Conferir(await _cenario.ConfirmarAsync(vencido.Id, etag: " "), Prazo, (null, DocumentoDaInscricaoErrorCodes.ETagObrigatorio));
        Conferir(await _cenario.ConfirmarAsync(vencido.Id), Prazo, (null, DocumentoDaInscricaoErrorCodes.ObjetoNaoEncontrado));
        _cenario.Convocacao.Agora = Inicio.AddDays(2);
        Conferir(await _cenario.ConfirmarAsync(vencido.Id), (null, DocumentoDaInscricaoErrorCodes.ObjetoNaoEncontrado));

        await NadaAlteradoAsync();
        (await _cenario.ConfirmarAsync(_cenario.ArquivoPendente().Id)).Resposta.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O prazo encerrado entre o início e a confirmação recusa, com o formulário ainda em rascunho")]
    public async Task Confirmar_PrazoEncerradoDepoisDoInicio_Recusa()
    {
        _cenario.Convocacao.Agora = Fim.AddMinutes(-5);
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente();
        _cenario.Convocacao.Agora = Fim.AddMinutes(5);

        Conferir(await _cenario.ConfirmarAsync(arquivo.Id), Prazo);

        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
        await NadaAlteradoAsync();
    }

    [Fact(DisplayName = "A confirmação põe o arquivo em verificação, avança a revisão e não mexe no preenchimento")]
    public async Task Confirmar_ArquivoPendente_PoeEmVerificacao()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente();

        (Result<ArquivoDaApresentacaoDto> resposta, IEnumerable<object> mensagens) = await _cenario.ConfirmarAsync(arquivo.Id);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        resposta.Value!.ArquivoId.Should().Be(arquivo.Id);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        mensagens.Should().ContainSingle().Which.Should().BeOfType<PedidoDeVerificacaoDeArquivo>();
        await _cenario.Convocacao.Inscricoes.Received(1).TentarAvancarRevisaoAsync(
            _cenario.Convocacao.InscricaoId, Revisao, false, Arg.Any<CancellationToken>());
        await _cenario.Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().ObterOuCriarAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "Quem perde a corrida pela revisão na confirmação devolve o arquivo ao pendente")]
    public async Task Confirmar_RevisaoAvancadaPorOutro_Conflito()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente();
        _cenario.Convocacao.RevisaoAvanca = false;

        Conferir(await _cenario.ConfirmarAsync(arquivo.Id), (null, DocumentoDaInscricaoErrorCodes.InscricaoAlterada));

        await _cenario.Documentos.Received(1).DesfazerReivindicacaoAsync(arquivo.Id, Arg.Any<CancellationToken>());
        await _cenario.Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory(DisplayName = "Arquivo de outra inscrição, da própria inscrição ou de outro formulário responde como inexistente, antes do prazo")]
    [InlineData(true, true, Formulario)]
    [InlineData(false, false, Formulario)]
    [InlineData(false, true, "OUTRO_FORMULARIO")]
    public async Task ConfirmarERemover_ArquivoQueNaoEDoFormulario_NaoEncontrado(bool deOutraInscricao, bool daConvocacao, string formulario)
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(formulario, deOutraInscricao ? Guid.CreateVersion7() : null, daConvocacao);
        _cenario.Convocacao.Agora = Fim.AddDays(1);

        Conferir(await _cenario.ConfirmarAsync(arquivo.Id), (null, DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado));
        (await _cenario.RemoverAsync(arquivo.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoNaoEncontrado);

        await NadaAlteradoAsync();
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
    }

    [Fact(DisplayName = "No prazo, o arquivo é removido, a limpeza é agendada e a revisão avança")]
    public async Task Remover_NoPrazo_RemoveEAgendaALimpeza()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente();
        arquivo.Confirmar("\"etag-do-put\"", new RelogioFixo(_cenario.Convocacao.Agora));

        (await _cenario.RemoverAsync(arquivo.Id)).IsSuccess.Should().BeTrue();

        await _cenario.Documentos.Received(1).RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        await _cenario.ArquivosAApagar.ReceivedWithAnyArgs().AgendarLimpezaAsync(default!, default, default);
        await _cenario.Convocacao.Inscricoes.Received(1).TentarAvancarRevisaoAsync(
            _cenario.Convocacao.InscricaoId, Revisao, false, Arg.Any<CancellationToken>());
        await _cenario.Convocacao.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Fora do prazo do formulário, o arquivo não é removido")]
    public async Task Remover_ForaDoPrazo_Recusa()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente();
        _cenario.Convocacao.Agora = Fim.AddDays(1);

        (await _cenario.RemoverAsync(arquivo.Id)).Error!.Code.Should().Be(FormularioProcessoErrorCodes.EnvioForaDoPrazo);

        await NadaAlteradoAsync();
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
    }

    [Theory(DisplayName = "Confirmar e remover travam o processo antes de ler a inscrição")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConfirmarERemover_TravamOProcessoAntesDeLer(bool confirmar)
    {
        Guid arquivo = _cenario.ArquivoPendente().Id;

        await (confirmar ? _cenario.ConfirmarAsync(arquivo) : (Task)_cenario.RemoverAsync(arquivo));

        Received.InOrder(() =>
        {
            _ = _cenario.Convocacao.Processos.TravarParaLeituraAsync(_cenario.Convocacao.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Convocacao.Consultas.ObterDonoDaUltimaPorProcessoECpfAsync(
                _cenario.Convocacao.ProcessoId, Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
            _ = _cenario.Documentos.ObterArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        });
    }

    private static void Conferir(
        (Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens) resultado, params (string?, string)[] esperadas)
    {
        resultado.Resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperadas);
        resultado.Mensagens.Should().BeEmpty();
    }

    private async Task NadaAlteradoAsync()
    {
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().TentarReivindicarConfirmacaoAsync(default, default!, default, default, default);
        await _cenario.Convocacao.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await _cenario.Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
