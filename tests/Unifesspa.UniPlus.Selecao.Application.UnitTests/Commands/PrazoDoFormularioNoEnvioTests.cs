namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PrazoDoFormularioNoEnvioTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task Iniciar_RetificacaoEstendePrazo_AceitaAposFimAntigo()
    {
        _cenario.Rascunho();
        DateTimeOffset agora = DivulgacaoDeTeste.DentroDoPeriodo;
        _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, agora.AddDays(-1)));
        VersaoConfiguracao retificada = _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, agora.AddDays(1));

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo, agora: agora);

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(e => e.Error.Message)));
        retificada.NumeroVersao.Should().Be(2);
        _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo)
            .PrazoDeEnvio!.Fim.Should().Be(agora.AddDays(-1));
    }

    [Fact]
    public async Task Iniciar_PrazoEncerrado_RecusaAntesDaOcorrenciaEApresentacao()
    {
        _cenario.Rascunho();
        FormularioProcesso formulario = _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Certidao.FormularioCodigo);
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Certidao, "inexistente", Guid.NewGuid());
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo,
            DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida, DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada);
    }

    [Fact]
    public async Task Iniciar_ExigenciaNaoEncontrada_NaoConferePrazo()
    {
        _cenario.Rascunho();
        FormularioProcesso formulario = _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo);
        formulario.DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(CenarioDosDocumentosDaInscricaoDeTeste.Exigencia("OUTRA"));
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }
    [Fact]
    public async Task Iniciar_TodasAsRecusasIndependentes_ConservaASequencia()
    {
        _cenario.Rascunho();
        _cenario.Configuracao.Coleta.Formularios.Single(f => f.Codigo == _cenario.Certidao.FormularioCodigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, DivulgacaoDeTeste.DentroDoPeriodo.AddDays(-1)));
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(
            _cenario.Certidao.Id, long.MaxValue, "image/png", "inexistente", Guid.NewGuid());
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(FormularioProcessoErrorCodes.EnvioForaDoPrazo,
            DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida, DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada,
            DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia, DocumentoDaInscricaoErrorCodes.TamanhoExcedido);
    }

}
