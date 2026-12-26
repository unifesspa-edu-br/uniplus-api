namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Rascunhos;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class TipoDeAtoDeReferenciaDaAnaliseTests
{
    private const string Campo = "tipoDeAtoDeReferenciaDaAnalise";
    private readonly CenarioDoRascunho _cenario = new();
    private readonly EsquemaDoDocumentoDaConfiguracao _esquema = new();

    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void Preparar_ComComprimentoDoTipo_ConfereOLimite(int comprimento, bool aceito)
    {
        JsonObject documento = JsonNode.Parse(CenarioDoRascunho.DocumentoValido())!.AsObject();
        documento["identificacao"]![Campo] = new string('A', comprimento);
        PreparacaoDoDocumentoDoRascunho preparacao = new(new LeituraDoDocumentoDaConfiguracao(_esquema));

        preparacao.Preparar(documento.ToJsonString()).IsSuccess.Should().Be(aceito);
    }

    [Fact]
    public void Ler_SemTipo_MantemAusencia()
    {
        JsonObject documento = JsonNode.Parse(CenarioDoRascunho.DocumentoValido())!.AsObject();

        _esquema.Avaliar(documento).Should().BeEmpty();
        DeclaracoesDoDocumentoLidas.De(documento).Identificacao.TipoDeAtoDeReferenciaDaAnalise.Should().BeNull();
    }

    [Fact]
    public async Task Exportar_TipoGravado_ConservaAoSalvarDeNovo()
    {
        JsonObject documento = JsonNode.Parse(CenarioDoRascunho.DocumentoValido())!.AsObject();
        documento["identificacao"]![Campo] = new string('A', 128);
        PreparacaoDoDocumentoDoRascunho preparacao = new(new LeituraDoDocumentoDaConfiguracao(_esquema));
        string guardado = preparacao.Preparar(documento.ToJsonString()).Value!.Documento.Conteudo;
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, guardado);

        JsonObject exportado = await _cenario.Exportacao.ExportarAsync(rascunho, CancellationToken.None);
        DocumentoPreparado novamente = preparacao.Preparar(exportado.ToJsonString()).Value!;
        rascunho.Substituir(novamente.Documento, rascunho.UnidadeAdministradoraOrigemId, CenarioDoRascunho.Precondicao(rascunho)).IsSuccess.Should().BeTrue();

        DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(rascunho.Documento)!.AsObject()).Identificacao.TipoDeAtoDeReferenciaDaAnalise.Should().Be(new string('A', 128));
    }
}
