namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A retificação aceita o arquivo como a exportação o entrega, com o nome e a sigla da unidade que cuida das bancas. Só o código vale:
/// o nome e a sigla gravados são os do cadastro, e a diferença neles não é mudança.
/// </summary>
public sealed class NomeESiglaDaUnidadeDasBancasNaRetificacaoTests
{
    private static readonly EsquemaDoDocumentoDaConfiguracao Esquema = new();
    private static readonly UnidadeResponsavelSnapshot Antiga = new(CenarioDoRascunho.Cga.Id, CenarioDoRascunho.Cga.Codigo, "ANT", "Nome antigo");
    private static readonly UnidadeResponsavelSnapshot DoCadastro = new(CenarioDoRascunho.Cga.Id, CenarioDoRascunho.Cga.Codigo, CenarioDoRascunho.Cga.Sigla, CenarioDoRascunho.Cga.Nome);

    [Theory(DisplayName = "O arquivo com nome e sigla antigos é aceito, e a versão guarda os do cadastro, na unidade mantida e na incluída")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retificar_NomeESiglaAntigosNoArquivo_GravaOsDoCadastro(bool jaDeclarada)
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(jaDeclarada);
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        if (!jaDeclarada) Escrever(enviado, Antiga);
        Etapa(enviado)["unidadeDasBancasNome"]!.GetValue<string>().Should().Be(Antiga.Nome);
        Etapa(enviado)["unidadeDasBancasSigla"]!.GetValue<string>().Should().Be(Antiga.Sigla);

        VersaoConfiguracao versao = await RetificarAsync(cenario, enviado);

        JsonNode gravada = Etapa(JsonNode.Parse(versao.ConfiguracaoCongelada)!.AsObject())["unidadeDasBancas"]!;
        gravada["origemId"]!.GetValue<Guid>().Should().Be(DoCadastro.OrigemId);
        gravada["codigo"]!.GetValue<string>().Should().Be(DoCadastro.Codigo);
        gravada["nome"]!.GetValue<string>().Should().Be(DoCadastro.Nome);
        gravada["sigla"]!.GetValue<string>().Should().Be(DoCadastro.Sigla);
    }

    [Theory(DisplayName = "Nome, sigla ou os dois diferentes com o mesmo código não são mudança")]
    [InlineData("Outro nome", null)]
    [InlineData(null, "OUTRA")]
    [InlineData("Outro nome", "OUTRA")]
    public async Task Comparar_NomeOuSiglaDiferentesComOMesmoCodigo_NaoEMudanca(string? nome, string? sigla)
    {
        VersaoConfiguracao versao = await VersaoPublicadaAsync();
        JsonObject enviado = Exportar(versao);
        if (nome is not null) Etapa(enviado)["unidadeDasBancasNome"] = nome;
        if (sigla is not null) Etapa(enviado)["unidadeDasBancasSigla"] = sigla;

        Comparar(versao, enviado).Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo exportado e devolvido sem edição não tem mudança alguma")]
    public async Task Comparar_ArquivoExportadoEDevolvido_NaoTemMudanca()
    {
        VersaoConfiguracao versao = await VersaoPublicadaAsync();
        JsonObject exportado = Exportar(versao);

        Etapa(exportado)["unidadeDasBancasCodigo"]!.GetValue<string>().Should().Be(DoCadastro.Codigo);
        Etapa(exportado)["unidadeDasBancasNome"]!.GetValue<string>().Should().Be(DoCadastro.Nome);
        Etapa(exportado)["unidadeDasBancasSigla"]!.GetValue<string>().Should().Be(DoCadastro.Sigla);
        Comparar(versao, exportado).Itens.Should().BeEmpty();
    }

    [Fact(DisplayName = "O código diferente é mudança: a comparação não ignora a unidade inteira")]
    public async Task Comparar_CodigoDiferente_EMudanca()
    {
        VersaoConfiguracao versao = await VersaoPublicadaAsync();
        JsonObject enviado = Exportar(versao);
        Etapa(enviado)["unidadeDasBancasCodigo"] = CenarioDoRascunho.Ceps.Codigo;

        Comparar(versao, enviado).Itens.Select(static item => item.Ponteiro).Should().Equal("/etapas/0/unidadeDasBancasCodigo");
    }

    private static CenarioDasExigenciasNaRetificacao Cenario(bool jaDeclarada)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(
            preparar: processo => processo.Etapas.Single().DefinirUnidadeDasBancas(jaDeclarada ? Antiga : null));
        cenario.Servicos.ComUnidades(ResolvedorDeUnidadeDeTeste.Com(UnidadesDeTeste.Ceps, DoCadastro));
        cenario.Servicos.ComCanonicalizer(new SnapshotPublicacaoCanonicalizer());
        return cenario;
    }

    private static async Task<VersaoConfiguracao> VersaoPublicadaAsync()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario(jaDeclarada: true);
        return await RetificarAsync(cenario, (JsonObject)cenario.Documento.DeepClone());
    }

    private static async Task<VersaoConfiguracao> RetificarAsync(CenarioDasExigenciasNaRetificacao cenario, JsonObject enviado)
    {
        VersaoConfiguracao? versao = null;
        cenario.Servicos.Repositorio.AdicionarVersaoConfiguracaoAsync(Arg.Do<VersaoConfiguracao>(nova => versao = nova), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        Result resultado = await cenario.RetificarAsync(enviado);

        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        versao.Should().NotBeNull();
        return versao!;
    }

    private static ProjecaoDaVersaoPublicada Projecao() => new(Esquema, NullLogger<ProjecaoDaVersaoPublicada>.Instance);

    private static JsonObject Exportar(VersaoConfiguracao versao) =>
        Projecao().Projetar(new(versao.ProcessoSeletivoId, versao.NumeroVersao, versao.VigenteAPartirDe, versao.ConfiguracaoCongelada)).Value!;

    // O arquivo passa pela mesma leitura do envio, com o esquema de verdade, que recusa a propriedade desconhecida.
    private static AlteracoesDoDocumento Comparar(VersaoConfiguracao versao, JsonObject enviado)
    {
        Result<DocumentoLido> lido = new LeituraDoDocumentoDaConfiguracao(Esquema).Ler(enviado.ToJsonString());
        lido.IsSuccess.Should().BeTrue(string.Join("; ", lido.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        return new ComparacaoComAVersaoBase(Projecao(), Esquema).Comparar(versao, lido.Value!.Documento);
    }

    private static JsonObject Etapa(JsonObject documento) => documento["etapas"]!.AsArray().Single()!.AsObject();

    private static void Escrever(JsonObject documento, UnidadeResponsavelSnapshot unidade)
    {
        JsonObject etapa = Etapa(documento);
        etapa["unidadeDasBancasCodigo"] = unidade.Codigo;
        etapa["unidadeDasBancasNome"] = unidade.Nome;
        etapa["unidadeDasBancasSigla"] = unidade.Sigla;
    }
}
