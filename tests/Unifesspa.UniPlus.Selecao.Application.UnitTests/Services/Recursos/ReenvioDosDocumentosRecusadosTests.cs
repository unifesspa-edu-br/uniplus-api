namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

public sealed class ReenvioDosDocumentosRecusadosTests
{
    [Fact(DisplayName = "A alteração sem um documento recusado informa o que falta")]
    public async Task Alterar_AposRetirarDocumentoRecusado_IndicaODocumentoAusente()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarTodosAsync(cenario);
        cenario.Documentos.Arquivos[0].RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        (await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise))).Errors.Should().BeEmpty();
        (await cenario.Retirar(cenario.Documentos.Arquivos[0].Id)).IsSuccess.Should().BeTrue();

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Alterar(CenarioDoRecurso.Pedido(
            "Peço também a revisão do peso da prova de matemática.", decisoes: habilitacao.DecisaoDaAnalise), "\"1\"");

        resposta.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(e =>
            e.Field == $"documentos.{HabilitacaoDoRecurso.Identidade}" && e.Error.Code == RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado);
        (await cenario.Recurso.ObterRecurso()).Versao.Should().Be(1);
    }

    [Fact(DisplayName = "O mesmo conteúdo anexado novamente é aceito no recurso")]
    public async Task Apresentar_MesmoConteudoAnexadoDeNovo_Aceita()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarTodosAsync(cenario);
        foreach (ArquivoDaApresentacao arquivo in cenario.Documentos.Arquivos)
        {
            arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        }

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Should().BeEmpty();
        cenario.Documentos.Arquivos.Should().OnlyContain(a => a.HashSha256 == new string('a', 64));
    }

    [Fact(DisplayName = "O mesmo conteúdo anexado de novo grava o documento reenviado para reexame")]
    public async Task Apresentar_MesmoConteudoAnexadoDeNovo_GravaOReenviado()
    {
        HabilitacaoDoRecurso habilitacao = new();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);
        await EnviarTodosAsync(cenario);
        foreach (ArquivoDaApresentacao arquivo in cenario.Documentos.Arquivos)
        {
            arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        }

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Should().BeEmpty();
        ConferirReenviados(cenario);
    }

    [Fact(DisplayName = "Os dois documentos recusados da mesma comprovação são exigidos")]
    public async Task Apresentar_DoisDocumentosDaMesmaComprovacao_IndicaOsDois()
    {
        HabilitacaoDoRecurso habilitacao = new() { DoisDocumentosNaMesmaComprovacao = true };
        habilitacao.RecusarDoisDocumentosDaMesmaComprovacao();
        CenarioDosDocumentosDoRecurso cenario = new(habilitacao: habilitacao);

        Result<RecursoRecebidoDto> resposta = await cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido(decisoes: habilitacao.DecisaoDaAnalise));

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ($"documentos.{HabilitacaoDoRecurso.Identidade}", RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado),
            ($"documentos.{HabilitacaoDoRecurso.Residencia}", RecursoErrorCodes.DocumentoNaoAceitoNaoAnexado));
    }

    private static void ConferirReenviados(CenarioDosDocumentosDoRecurso cenario)
    {
        cenario.Recurso.Recursos.Reenviados.Select(static d => (d.ExigenciaId, d.OcorrenciaId)).Should().BeEquivalentTo(new (Guid, string?)[]
        {
            (HabilitacaoDoRecurso.Identidade, null), (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa),
            (HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa),
        });
        cenario.Recurso.Recursos.Reenviados.Should().OnlyContain(static d => d.ItemDoParecerId != Guid.Empty && d.BancaId != Guid.Empty);
        Guid versao = cenario.Recurso.Recursos.Versoes.Single().Id;
        cenario.Recurso.Recursos.Reenviados.Should().OnlyContain(d => d.VersaoDoRecursoId == versao);
        Guid[] anexados = [.. cenario.Documentos.Arquivos.Select(static arquivo => arquivo.Id)];
        cenario.Recurso.Recursos.Reenviados.Should().OnlyContain(d => anexados.Contains(d.ArquivoId));
    }

    private static async Task EnviarTodosAsync(CenarioDosDocumentosDoRecurso cenario)
    {
        await EnviarAsync(cenario, HabilitacaoDoRecurso.Identidade, null);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa);
        await EnviarAsync(cenario, HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.SegundaPessoa);
    }

    private static async Task EnviarAsync(CenarioDosDocumentosDoRecurso cenario, Guid exigencia, string? pessoa)
    {
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await cenario.Iniciar(exigencia, ocorrencia: pessoa);
        iniciado.Errors.Should().BeEmpty();
        (await cenario.Confirmar(iniciado.Value!.ArquivoId)).Resposta.Errors.Should().BeEmpty();
    }
}
