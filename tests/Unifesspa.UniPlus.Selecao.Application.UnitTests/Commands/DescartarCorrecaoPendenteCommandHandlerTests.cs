namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DescartarCorrecaoPendenteCommandHandlerTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Descartar_VariasCorrecoes_RemoveTodas()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        CorrecaoPendente primeira = CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario);
        CorrecaoPendente segunda = CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario);
        ConfigurarCorrecoes(inscricao, primeira, segunda);
        (await Descartar()).IsSuccess.Should().BeTrue();
        await _cenario.Correcoes.Received(1).RemoverAsync(primeira, Arg.Any<CancellationToken>());
        await _cenario.Correcoes.Received(1).RemoverAsync(segunda, Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Descartar_SemCorrecao_Recusa()
    {
        _cenario.ComFormularioEnviado();
        (await Descartar()).Error!.Code.Should().Be(InscricaoErrorCodes.CorrecaoPendenteNaoEncontrada);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
    }

    [Fact]
    public async Task Descartar_RevisaoAlterada_NaoRemoveNemAgenda()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ConfigurarCorrecoes(inscricao, CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario));
        _cenario.Inscricoes.TentarAvancarRevisaoAsync(inscricao.Id, inscricao.Revisao, false, Arg.Any<CancellationToken>()).Returns(false);
        (await Descartar()).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().RemoverAsync(default!, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ListarArquivosDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Descartar_ArquivoDaCorrecao_AgendaLimpezaSemAgendarEnviado()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario);
        ConfigurarCorrecoes(inscricao, correcao);
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _cenario.Laudo, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id), inscricao.Id,
            _cenario.Laudo, "application/pdf", 2048, DivulgacaoDeTeste.Relogio, PrazosDoArquivoEnviado.Envio).Value!;
        arquivo.Confirmar("etag", DivulgacaoDeTeste.Relogio);
        ArquivoDaApresentacao enviado = _cenario.ArquivoPendente(inscricao);
        enviado.Confirmar("etag", DivulgacaoDeTeste.Relogio);
        _cenario.Documentos.ListarDocumentosPorCorrecoesAsync(Arg.Is<CorrecoesDaInscricao>(c => c.Todas.Contains(correcao)), Arg.Any<CancellationToken>()).Returns([documento]);
        _cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([arquivo, enviado]);
        (await Descartar()).IsSuccess.Should().BeTrue();
        await _cenario.ArquivosAApagar.Received(1).AgendarLimpezaAsync(arquivo.ChaveDefinitivaPrevista, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _cenario.ArquivosAApagar.DidNotReceive().AgendarLimpezaAsync(enviado.ChaveDefinitivaPrevista, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Descartar_OutraPessoa_RecusaAntesDeLerCorrecoes()
    {
        _cenario.ComFormularioEnviado();
        (await Descartar(_cenario.Usuario("outra-conta"))).Error!.Code.Should().Be(InscricaoErrorCodes.DonoDivergente);
        await _cenario.Consultas.DidNotReceiveWithAnyArgs().ObterPorIdECpfEContaAsync(default, default!, default!, default);
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ListarArquivosDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Descartar_ParteDasCorrecoes_RemoveSomenteAsRecebidas()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        CorrecaoPendente recebida = CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario);
        CorrecaoPendente outra = CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario);
        ConfigurarCorrecoes(inscricao, recebida, outra);
        CorrecoesDaInscricao recebidas = new(inscricao.Id, new Dictionary<string, Guid> { ["RECEBIDO"] = recebida.PreenchimentoId }, [recebida]);
        DescarteDaCorrecaoPendente descarte = new(_cenario.Inscricoes, _cenario.Correcoes, _cenario.Documentos, _cenario.ArquivosAApagar, DivulgacaoDeTeste.Relogio);
        (await descarte.DescartarAsync(inscricao, recebidas, CancellationToken.None)).IsSuccess.Should().BeTrue();
        await _cenario.Correcoes.Received(1).RemoverAsync(recebida, Arg.Any<CancellationToken>());
        await _cenario.Correcoes.DidNotReceive().RemoverAsync(outra, Arg.Any<CancellationToken>());
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().ObterDaInscricaoAsync(default, default);
    }

    private void ConfigurarCorrecoes(Inscricao inscricao, params CorrecaoPendente[] correcoes) =>
        _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>())
            .Returns(new CorrecoesDaInscricao(inscricao.Id, correcoes.ToDictionary(c => c.PreenchimentoId.ToString(), c => c.PreenchimentoId, StringComparer.Ordinal), correcoes));

    private Task<Result> Descartar(IUserContext? usuario = null) =>
        DescartarCorrecaoPendenteCommandHandler.Handle(new DescartarCorrecaoPendenteCommand(_cenario.ProcessoId), _cenario.Acesso(usuario),
            new DescarteDaCorrecaoPendente(_cenario.Inscricoes, _cenario.Correcoes, _cenario.Documentos, _cenario.ArquivosAApagar, DivulgacaoDeTeste.Relogio),
            _cenario.Correcoes, _cenario.UnidadeDeTrabalho, CancellationToken.None);
}
