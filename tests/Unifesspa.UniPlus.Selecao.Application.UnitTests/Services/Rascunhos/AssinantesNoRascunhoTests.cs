namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AssinantesNoRascunhoTests
{
    private readonly CenarioDoRascunho _cenario = new();

    private static string Documento(string assinantes) => $$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [ { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO"{{assinantes}} } ] },
          {{CenarioDoRascunho.SemProvaPresencial}} }
        """;

    private void TipoCadastrado() => _cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
        [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);

    private Task<Result<RascunhoSalvoDto>> SalvarAsync(string documento) => CriarRascunhoDeProcessoSeletivoCommandHandler.Handle(
        new(documento), _cenario.Preparacao, _cenario.UnidadesDoDocumento, _cenario.Rascunhos, _cenario.UnitOfWork, _cenario.Diagnostico, CancellationToken.None);

    [Fact(DisplayName = "Dois assinantes desconhecidos recusam o salvamento nas duas posições sem expor os códigos")]
    public async Task Salvar_DoisDesconhecidos_RecusaSemGravar()
    {
        TipoCadastrado();
        Result<RascunhoSalvoDto> resultado = await SalvarAsync(Documento(""", "assinantes": ["conta-ficticia-a", "conta-ficticia-b"] """));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/assinantes/0", AssinantesErrorCodes.NaoCadastrado),
            ("/cronograma/fases/0/assinantes/1", AssinantesErrorCodes.NaoCadastrado));
        resultado.Errors.Should().OnlyContain(static erro => !erro.Error.Message.Contains("conta-ficticia", StringComparison.Ordinal));
        await _cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A fase com tipo desconhecido não é adotada; ao corrigir o tipo, o assinante desconhecido impede salvar")]
    public async Task Salvar_TipoCorrigido_ConfereAssinanteDaFaseAdotada()
    {
        string documento = Documento(""", "assinantes": ["conta-ficticia-a"] """);
        Result<RascunhoSalvoDto> inicial = await SalvarAsync(documento);
        inicial.IsSuccess.Should().BeTrue();
        inicial.Value!.Diagnosticos.Should().Contain(erro => erro.Field == "/cronograma/fases/0/tipoFaseCodigo");
        TipoCadastrado();
        Result<RascunhoSalvoDto> corrigido = await SalvarAsync(documento);
        corrigido.Errors.Should().ContainSingle(erro => erro.Error.Code == AssinantesErrorCodes.NaoCadastrado);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Assinante inativo salva o rascunho com diagnóstico")]
    public async Task Salvar_AssinanteInativo_GravaComDiagnostico()
    {
        TipoCadastrado();
        _cenario.Assinantes.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new AssinanteView("conta-ficticia-a", "Pessoa fictícia", Guid.CreateVersion7(), false, false)]);
        Result<RascunhoSalvoDto> resultado = await SalvarAsync(Documento(""", "assinantes": ["conta-ficticia-a"] """));
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Diagnosticos.Should().Contain(erro => erro.Error.Code == AssinantesErrorCodes.Inativo);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Fase sem assinantes não consulta o cadastro")]
    public async Task Salvar_SemLista_NaoConsultaCadastro()
    {
        TipoCadastrado();
        (await SalvarAsync(Documento(""))).IsSuccess.Should().BeTrue();
        await _cenario.Assinantes.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }
    [Theory(DisplayName = "A exportação preserva a lista de assinantes e omite lista vazia")]
    [InlineData(", \"assinantes\": [\"conta-ficticia-a\"]", true)]
    [InlineData(", \"assinantes\": []", false)]
    [InlineData("", false)]
    public async Task Exportar_ListaDeAssinantes_PreservaOuOmite(string lista, bool presente)
    {
        Unifesspa.UniPlus.Kernel.Results.Result<Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos.DocumentoPreparado> preparado = _cenario.Preparacao.Preparar(Documento(lista));
        RascunhoDeProcessoSeletivo rascunho = RascunhoDeProcessoSeletivo.Criar(CenarioDoRascunho.Ceps.Id, preparado.Value!.Documento).Value!;
        System.Text.Json.Nodes.JsonObject exportado = await _cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        exportado["cronograma"]!["fases"]![0]!.AsObject().ContainsKey("assinantes").Should().Be(presente);
        if (presente) exportado["cronograma"]!["fases"]![0]!["assinantes"]![0]!.GetValue<string>().Should().Be("conta-ficticia-a");
    }

    [Theory(DisplayName = "A exportação omite assinantes vazios ou nulos sem alterar o documento guardado")]
    [InlineData("[]")]
    [InlineData("null")]
    public async Task Exportar_AssinantesVaziosOuNulos_PreservaDocumentoGuardado(string valor)
    {
        string documento = Documento($", \"assinantes\": {valor}");
        DocumentoDoRascunho guardado = DocumentoDoRascunho.Criar(documento, null).Value!;
        RascunhoDeProcessoSeletivo rascunho = RascunhoDeProcessoSeletivo.Criar(CenarioDoRascunho.Ceps.Id, guardado).Value!;
        System.Text.Json.Nodes.JsonObject exportado = await _cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        exportado["cronograma"]!["fases"]![0]!.AsObject().ContainsKey("assinantes").Should().BeFalse();
        rascunho.Documento.Should().Be(documento);
    }

}
