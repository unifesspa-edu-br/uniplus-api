namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

/// <summary>
/// A importação aceita o arquivo como a exportação o entrega, com o nome e a sigla da unidade que cuida das bancas. Só o código fica
/// guardado, e o processo que nasce do arquivo recebe o nome e a sigla do cadastro.
/// </summary>
public sealed class NomeESiglaDaUnidadeDasBancasNaImportacaoTests
{
    private readonly CenarioDoRascunho _cenario = new();

    public NomeESiglaDaUnidadeDasBancasNaImportacaoTests()
    {
        EsquemaDoDocumentoDaConfiguracao esquema = new();
        _cenario.Esquema.Forma.Returns(esquema.Forma);
        _cenario.Esquema.Avaliar(Arg.Any<JsonObject>()).Returns(chamada => esquema.Avaliar(chamada.Arg<JsonObject>()));
        _cenario.TiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoEtapaView(Guid.CreateVersion7(), "PROVA", "Prova", null, new AvaliacaoDasEtapasView(true, true, false, false, []))]);
    }

    [Fact(DisplayName = "O arquivo com nome e sigla antigos é aceito, e o processo recebe os do cadastro")]
    public async Task Importar_NomeESiglaAntigosNoArquivo_UsaOsDoCadastro()
    {
        RascunhoDeProcessoSeletivo rascunho = await ImportarAsync(Arquivo("Nome antigo", "ANT"));

        EtapaProcesso etapa = (await MontarAsync(rascunho)).Etapas.Single();

        etapa.UnidadeDasBancas.Should().Be(new UnidadeResponsavelSnapshot(
            CenarioDoRascunho.Cga.Id, CenarioDoRascunho.Cga.Codigo, CenarioDoRascunho.Cga.Sigla, CenarioDoRascunho.Cga.Nome));
    }

    [Theory(DisplayName = "Nome ou sigla diferentes com o mesmo código guardam o mesmo documento")]
    [InlineData("Outro nome", "CGA")]
    [InlineData("Nome antigo", "OUTRA")]
    [InlineData(null, null)]
    public async Task Importar_NomeOuSiglaDiferentesComOMesmoCodigo_GuardaOMesmoDocumento(string? nome, string? sigla)
    {
        RascunhoDeProcessoSeletivo primeiro = await ImportarAsync(Arquivo("Nome antigo", "CGA"));

        RascunhoDeProcessoSeletivo segundo = await ImportarAsync(Arquivo(nome, sigla));

        MesmoDocumento(segundo.Documento, primeiro.Documento);
    }

    [Fact(DisplayName = "O arquivo exportado e devolvido guarda o mesmo documento")]
    public async Task Importar_ArquivoExportadoEDevolvido_GuardaOMesmoDocumento()
    {
        RascunhoDeProcessoSeletivo rascunho = await ImportarAsync(Arquivo(null, null));
        string guardado = rascunho.Documento;
        JsonObject exportado = await _cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        exportado["etapas"]![0]!["unidadeDasBancasNome"]!.GetValue<string>().Should().Be(CenarioDoRascunho.Cga.Nome);
        exportado["etapas"]![0]!["unidadeDasBancasSigla"]!.GetValue<string>().Should().Be(CenarioDoRascunho.Cga.Sigla);

        RascunhoDeProcessoSeletivo devolvido = await ImportarAsync(exportado.ToJsonString());

        MesmoDocumento(devolvido.Documento, guardado);
    }

    private static void MesmoDocumento(string obtido, string esperado) =>
        JsonNode.DeepEquals(JsonNode.Parse(obtido), JsonNode.Parse(esperado)).Should().BeTrue(obtido);

    private async Task<RascunhoDeProcessoSeletivo> ImportarAsync(string arquivo)
    {
        RascunhoDeProcessoSeletivo? rascunho = null;
        await _cenario.Rascunhos.AdicionarAsync(Arg.Do<RascunhoDeProcessoSeletivo>(novo => rascunho = novo), Arg.Any<CancellationToken>());

        Result<RascunhoSalvoDto> salvo = await CriarRascunhoDeProcessoSeletivoCommandHandler.Handle(
            new CriarRascunhoDeProcessoSeletivoCommand(arquivo), _cenario.Preparacao, _cenario.UnidadesDoDocumento,
            _cenario.Rascunhos, _cenario.UnitOfWork, _cenario.Diagnostico, CancellationToken.None);

        salvo.IsSuccess.Should().BeTrue(string.Join("; ", salvo.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        rascunho.Should().NotBeNull();
        return rascunho!;
    }

    private async Task<ProcessoSeletivo> MontarAsync(RascunhoDeProcessoSeletivo rascunho)
    {
        InstanteDoComando instante = new(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero), new DateOnly(2026, 11, 28));
        Result<ConfiguracaoDoRascunho> montada = await new ConfiguracaoDoRascunhoAPublicar(_cenario.Leitura, _cenario.UnidadesDoDocumento)
            .MontarAsync(rascunho, instante, CancellationToken.None);
        montada.IsSuccess.Should().BeTrue(montada.Error?.Message);
        return montada.Value!.Processo;
    }

    private static string Arquivo(string? nome, string? sigla)
    {
        JsonObject documento = JsonNode.Parse(CenarioDoRascunho.DocumentoValido())!.AsObject();
        JsonObject etapa = JsonNode.Parse(DocumentoDaEtapa)!.AsObject();
        if (nome is not null) etapa["unidadeDasBancasNome"] = nome;
        if (sigla is not null) etapa["unidadeDasBancasSigla"] = sigla;
        documento["etapas"] = new JsonArray(etapa);
        return documento.ToJsonString();
    }

    private const string DocumentoDaEtapa = """{ "chave": "prova", "nome": "Prova", "carater": "CLASSIFICATORIA", "tipoEtapaCodigo": "PROVA", "unidadeDasBancasCodigo": "CGA" }""";
}
