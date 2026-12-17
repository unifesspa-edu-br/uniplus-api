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

    [Fact(DisplayName = "Assinante desconhecido impede salvar mesmo quando a fase não é adotada")]
    public async Task Salvar_TipoDesconhecido_RecusaAssinanteDesconhecido()
    {
        string documento = Documento(""", "assinantes": ["conta-ficticia-a"] """);
        Result<RascunhoSalvoDto> inicial = await SalvarAsync(documento);
        inicial.Errors.Should().ContainSingle(erro => erro.Field == "/cronograma/fases/0/assinantes/0" && erro.Error.Code == AssinantesErrorCodes.NaoCadastrado);
        inicial.Errors[0].Identificadores.Should().Equal(new IdentificadorDoItem("fases", "inscricao"));
        inicial.Errors[0].Error.Message.Should().NotContain("conta-ficticia-a");
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Theory(DisplayName = "Fase não adotada aceita pessoa cadastrada inativa ou sem aceite")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public async Task Salvar_FaseNaoAdotadaComPessoaCadastrada_NaoRecusa(bool ativa, bool aceite)
    {
        _cenario.Assinantes.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new AssinanteView("conta-ficticia-a", "Pessoa fictícia", Guid.CreateVersion7(), ativa, aceite)]);
        Result<RascunhoSalvoDto> resultado = await SalvarAsync(Documento(""", "assinantes": ["conta-ficticia-a"] """));
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Diagnosticos.Should().NotContain(erro => erro.Error.Code == AssinantesErrorCodes.Inativo || erro.Error.Code == AssinantesErrorCodes.SemAceiteVigente);
    }

    [Fact(DisplayName = "As recusas de fases adotadas e não adotadas seguem a ordem do documento")]
    public async Task Salvar_FasesAdotadasENaoAdotadas_RecusaNaOrdemDoDocumento()
    {
        TipoCadastrado();
        string documento = Documento(""", "assinantes": ["conta-ficticia-a"] """).Replace(
            "{ \"chave\": \"inscricao\"", "{ \"chave\": \"desconhecida\", \"tipoFaseCodigo\": \"OUTRA\", \"assinantes\": [\"conta-ficticia-b\"] }, { \"chave\": \"inscricao\"", StringComparison.Ordinal);
        Result<RascunhoSalvoDto> resultado = await SalvarAsync(documento);
        resultado.Errors.Select(static erro => erro.Field).Should().Equal("/cronograma/fases/0/assinantes/0", "/cronograma/fases/1/assinantes/0");
        resultado.Errors.Select(static erro => erro.Identificadores!.Single().Identificador).Should().Equal("desconhecida", "inscricao");
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "A recusa identifica a segunda fase quando as fases têm o mesmo tipo")]
    public async Task Salvar_FasesDoMesmoTipoComDesconhecidoNaSegunda_IdentificaSegundaFase()
    {
        TipoCadastrado();
        string documento = Documento("").Replace(
            "{ \"chave\": \"inscricao\"", "{ \"chave\": \"primeira\", \"tipoFaseCodigo\": \"INSCRICAO\" }, { \"chave\": \"segunda\", \"assinantes\": [\"conta-ficticia-a\"]", StringComparison.Ordinal);
        Result<RascunhoSalvoDto> resultado = await SalvarAsync(documento);
        resultado.Errors.Should().ContainSingle(erro => erro.Field == "/cronograma/fases/1/assinantes/0" && erro.Error.Code == AssinantesErrorCodes.NaoCadastrado);
        resultado.Errors[0].Identificadores.Should().Equal(new IdentificadorDoItem("fases", "segunda"));
    }

    [Fact(DisplayName = "Substituição recusa assinante desconhecido de fase não adotada sem gravar")]
    public async Task Substituir_FaseNaoAdotadaComAssinanteDesconhecido_NaoGrava()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        string original = rascunho.Documento;
        Result<RascunhoSalvoDto> resultado = await SubstituirRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new(rascunho.Id, Documento(""", "assinantes": ["conta-ficticia-a"] """), CenarioDoRascunho.Precondicao(rascunho)),
            _cenario.Preparacao, _cenario.UnidadesDoDocumento, _cenario.Bloqueio, _cenario.UnitOfWork, _cenario.Diagnostico, CancellationToken.None);
        resultado.Errors.Should().ContainSingle(erro => erro.Error.Code == AssinantesErrorCodes.NaoCadastrado);
        rascunho.Documento.Should().Be(original);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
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
        resultado.Value.Diagnosticos.Single(erro => erro.Error.Code == AssinantesErrorCodes.Inativo).Identificadores.Should().Equal(new IdentificadorDoItem("fases", "inscricao"));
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
