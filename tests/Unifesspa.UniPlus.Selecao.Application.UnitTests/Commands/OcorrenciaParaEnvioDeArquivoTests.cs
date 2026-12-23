namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class OcorrenciaParaEnvioDeArquivoTests
{
    private const string PessoaNova = "pessoa-1";
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Iniciar_OcorrenciaNaoGravada_Recusa()
    {
        _cenario.Rascunho();
        (await _cenario.Iniciar(_cenario.Certidao, PessoaNova)).Error!.Code
            .Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    [Fact]
    public async Task Iniciar_PessoaNovaEmGrupoVazioDepoisDoEnvio_Aceita()
    {
        _cenario.ComFormularioEnviado();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, PessoaNova);

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(e => e.Error.Message)));
    }

    [Fact]
    public async Task Iniciar_PessoaNovaEmFormularioQueNaoRecebeCorrecao_Recusa()
    {
        Inscricao enviada = _cenario.ComFormularioEnviado();
        _cenario.Correcoes.ObterDaInscricaoAsync(enviada.Id, Arg.Any<CancellationToken>())
            .Returns(new CorrecoesDaInscricao(enviada.Id, new Dictionary<string, Guid>(StringComparer.Ordinal), []));

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, PessoaNova);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    [Fact]
    public async Task Iniciar_PessoaNovaComPrazoEncerrado_RecusaSomenteOPrazo()
    {
        _cenario.ComFormularioEnviado();
        EncerrarPrazoDaCertidao();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, PessoaNova);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Fact]
    public async Task Iniciar_OcorrenciaEmBrancoComPrazoEncerrado_DevolveAsDuasRecusas()
    {
        _cenario.ComFormularioEnviado();
        EncerrarPrazoDaCertidao();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, " ");

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            FormularioProcessoErrorCodes.EnvioForaDoPrazo, DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    [Fact]
    public async Task Iniciar_GrupoSoNaVersaoDaInscricao_Aceita()
    {
        _cenario.ComFormularioEnviado();
        _cenario.Divulgar(_cenario.ConfiguracaoComOGrupoForaDaInscricao());

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, PessoaNova);

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(e => e.Error.Message)));
    }

    [Fact]
    public async Task Iniciar_GrupoSoNaVersaoAtualDoProcesso_Recusa()
    {
        _cenario.ComFormularioEnviado();
        _cenario.TirarOGrupoDaInscricaoNaVersaoDela();
        _cenario.Divulgar(_cenario.Configuracao);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, PessoaNova);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    private void EncerrarPrazoDaCertidao() =>
        _cenario.RetificarPrazoDoFormulario(_cenario.Certidao.FormularioCodigo, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1));
}
