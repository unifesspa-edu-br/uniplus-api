namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoEnvioNaConvocacao;
using static CenarioDoRascunhoDaConvocacao;

public sealed class IniciarEnvioDeDocumentoNaConvocacaoCommandHandlerTests
{
    private const string TipoNuncaAceito = "application/vnd.ms-excel";

    private readonly CenarioDoEnvioNaConvocacao _cenario = new();

    [Fact(DisplayName = "Fora do prazo, o que falta e o que o arquivo tem de errado saem juntos, e cada correção leva à seguinte")]
    public async Task Handle_TudoErrado_SomaAsRecusasIndependentes()
    {
        _cenario.Convocacao.Agora = Fim.AddDays(1);
        (string?, string) prazo = (null, FormularioProcessoErrorCodes.EnvioForaDoPrazo);
        await ConferirSemExigenciaDoFormularioAsync(prazo);
        Conferir(await PedidoErradoDaCertidaoAsync(), [prazo, .. RecusasDaCertidao]);
        _cenario.Convocacao.Agora = Inicio.AddDays(1);
        Conferir(await PedidoErradoDaCertidaoAsync(), RecusasDaCertidao);

        await NadaAlteradoAsync();
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> aceito = await _cenario.IniciarAsync(_cenario.Certidao.Id, PessoaGuardada);
        aceito.IsSuccess.Should().BeTrue(aceito.Error?.Message);
    }

    // Sem exigência deste formulário, saem o que falta no pedido e o que nenhuma exigência aceita.
    private async Task ConferirSemExigenciaDoFormularioAsync((string?, string) prazo)
    {

        Conferir(await _cenario.IniciarAsync(null, tipoDeMidia: TipoNuncaAceito, tamanhoBytes: null), prazo,
            ("exigenciaId", CodigosDeValidacao.Obrigatorio), ("tamanhoBytes", CodigosDeValidacao.Obrigatorio),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia));
        Conferir(await _cenario.IniciarAsync(_cenario.DeOutroFormulario.Id, tipoDeMidia: TipoNuncaAceito, tamanhoBytes: 0), prazo,
            ("exigenciaId", DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia), ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.ArquivoVazio));
    }

    [Fact(DisplayName = "A revisão avança antes de criar o preenchimento e o documento, sem regravar a inscrição")]
    public async Task Handle_PedidoCorreto_AvancaARevisaoAntesDeCriar()
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> aceito = await _cenario.IniciarAsync(_cenario.Certidao.Id, PessoaGuardada);

        aceito.IsSuccess.Should().BeTrue(aceito.Error?.Message);
        Received.InOrder(() =>
        {
            _ = _cenario.Convocacao.Inscricoes.TentarAvancarRevisaoAsync(_cenario.Convocacao.InscricaoId, Revisao, false, Arg.Any<CancellationToken>());
            _ = _cenario.Convocacao.Preenchimentos.ObterOuCriarAsync(_cenario.Convocacao.InscricaoId,
                Arg.Is<ConvocacaoDoPreenchimento>(c => c.Id == _cenario.Convocacao.ConvocacaoId), Formulario, Arg.Any<CancellationToken>());
            _ = _cenario.Documentos.AdicionarApresentacaoAsync(
                Arg.Is<ApresentacaoDeDocumento>(a => a.PreenchimentoId == _cenario.PreenchimentoProprio && a.MembroId == PessoaGuardada),
                Arg.Any<CancellationToken>());
            _ = _cenario.Convocacao.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
        await _cenario.Convocacao.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
    }

    [Fact(DisplayName = "Quem perde a corrida pela revisão é recusado com conflito, sem criar preenchimento nem arquivo")]
    public async Task Handle_RevisaoAvancadaPorOutro_Conflito()
    {
        _cenario.Convocacao.RevisaoAvanca = false;

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> recusado = await _cenario.IniciarAsync(_cenario.Laudo.Id);

        recusado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);
        await _cenario.Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().ObterOuCriarAsync(default, default!, default!, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarArquivoAsync(default!, default);
    }

    [Theory(DisplayName = "O documento que nasceu em outra convocação passa ao preenchimento desta, informado ou não no pedido")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_DocumentoDeOutraConvocacao_PassaAoPreenchimentoDesta(bool informado)
    {
        ApresentacaoDeDocumento existente = ApresentacaoDeDocumento.Criar(
            _cenario.Convocacao.InscricaoId, Guid.CreateVersion7(), _cenario.Laudo, null, null).Value!;
        _cenario.Documentos.ObterApresentacaoAsync(existente.Id, Arg.Any<CancellationToken>()).Returns(existente);
        _cenario.Documentos.ObterApresentacaoVigenteAsync(
            _cenario.Convocacao.InscricaoId, _cenario.Laudo.Id, null, null, Arg.Any<CancellationToken>()).Returns(existente);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> aceito = await _cenario.IniciarAsync(
            _cenario.Laudo.Id, apresentacaoId: informado ? existente.Id : null);

        aceito.IsSuccess.Should().BeTrue(aceito.Error?.Message);
        aceito.Value!.ApresentacaoId.Should().Be(existente.Id);
        existente.PreenchimentoId.Should().Be(_cenario.PreenchimentoProprio);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarApresentacaoAsync(default!, default);
    }

    [Fact(DisplayName = "O processo é travado antes de ler a inscrição e as versões")]
    public async Task Handle_TravaOProcessoAntesDeLer()
    {
        await _cenario.IniciarAsync(_cenario.Laudo.Id);

        Received.InOrder(() =>
        {
            _ = _cenario.Convocacao.Processos.TravarParaLeituraAsync(_cenario.Convocacao.ProcessoId, Arg.Any<CancellationToken>());
            _ = _cenario.Convocacao.Consultas.ObterDonoDaUltimaPorProcessoECpfAsync(
                _cenario.Convocacao.ProcessoId, Arg.Any<Cpf>(), Arg.Any<CancellationToken>());
            _ = _cenario.Convocacao.Processos.ObterVersoesAsync(_cenario.Convocacao.ProcessoId, Arg.Any<CancellationToken>());
        });
    }

    private static (string?, string)[] RecusasDaCertidao =>
    [
        ("ocorrenciaId", DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida),
        ("apresentacaoId", DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada),
        ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia),
        ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.TamanhoExcedido),
    ];

    private Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> PedidoErradoDaCertidaoAsync() =>
        _cenario.IniciarAsync(_cenario.Certidao.Id, "irmao", Guid.CreateVersion7(), "image/png", 100_000_000);

    private static void Conferir(Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado, params (string?, string)[] esperadas) =>
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperadas);

    private async Task NadaAlteradoAsync()
    {
        await _cenario.Convocacao.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarArquivoAsync(default!, default);
        await _cenario.Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
