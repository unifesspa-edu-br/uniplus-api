namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

public sealed class ModelosSemeadosTests
{
    [Fact]
    public void AplicarModelos_TodosOsModelosDasSementes_AceitaOsItensBasicos()
    {
        List<ComandoDaSemente> modelos = [.. SementesDaConfiguracao.Comandos().Where(static c => c.Item?.Tipo == TipoDoItemDaSemente.Modelo)];
        modelos.Should().HaveCountGreaterThanOrEqualTo(4);
        modelos.Select(static m => m.Item!.Codigo).Should().Contain(
            [SementePsrMedicina2027.ModeloDeInscricaoComProva, SementePsrMedicina2027.ModeloDeInscricaoSemProva,
             SementePsrMedicina2027.ModeloDeHabilitacao, SementeIsencaoDaTaxa.ModeloDeIsencao]);

        List<string> recusas = [.. modelos.SelectMany(RecusasDoModelo)];
        recusas.Should().BeEmpty();
    }

    [Fact]
    public void ModelosSemeados_AplicacaoELeituraParaEdicao_AceitamDadosBasicos()
    {
        List<ComandoDaSemente> modelos = [.. SementesDaConfiguracao.Comandos().Where(static c => c.Item?.Tipo == TipoDoItemDaSemente.Modelo)];
        modelos.Select(static m => m.Item!.Codigo).Should().Contain(
            [SementePsrMedicina2027.ModeloDeInscricaoComProva, SementePsrMedicina2027.ModeloDeInscricaoSemProva,
             SementePsrMedicina2027.ModeloDeHabilitacao, SementeIsencaoDaTaxa.ModeloDeIsencao]);
        foreach (ComandoDaSemente modelo in modelos) ConferirIdaEVolta(modelo);
    }

    [Fact]
    public void FormatosPropriosDaExigencia_SobrevivemAoArmazenamentoEALeituraDoModelo()
    {
        RequisitosDoDocumentoDoModelo requisitos = RequisitosLidosDoDocumento.Ler(new(FormatosPermitidos: ["PDF"])).Declarados!;
        DocumentoExigidoDoModelo exigencia = new("INSCRICAO", "RG", null, new(false, null, []), requisitos.NaFormaGravada());
        ConteudoDoModelo original = new(null, [], [], [], [], [], new([exigencia], []));

        ConteudoDoModelo lido = ConteudoDoModeloJson.Desserializar(ConteudoDoModeloJson.Serializar(original));

        lido.ParaEntrada().ConjuntoDeDocumentos!.DocumentosExigidos.Should().ContainSingle()
            .Which.Requisitos!.FormatosPermitidos.Should().Equal("PDF");
    }

    private static void ConferirIdaEVolta(ComandoDaSemente modelo)
    {
        ConteudoDoModeloInput conteudo = LerConteudo(modelo);
        (IReadOnlyList<DadoColetadoInput> mesclados, _, List<FieldError> erros) =
            ConjuntoBasicoDaInscricao.MesclarItens(conteudo.Itens!, conteudo.Grupos ?? []);
        erros.Should().BeEmpty($"aplicação de {modelo.Item!.Codigo}");
        DadoColetadoInput[] enviados = LerItensBasicos(mesclados);
        enviados.Select(static item => item.DadoCodigo).Should().BeEquivalentTo(ConjuntoBasicoDaInscricao.Dados);
        (_, _, List<FieldError> errosEdicao) = ConjuntoBasicoDaInscricao.MesclarItens(enviados, []);
        errosEdicao.Should().BeEmpty($"edição de {modelo.Item.Codigo}");
    }

    private static DadoColetadoInput[] LerItensBasicos(IReadOnlyList<DadoColetadoInput> mesclados)
    {
        RecusasDaLeituraDoModelo recusas = new();
        LeituraDosCamposDoModelo leitor = new(recusas, new Dictionary<string, string>());
        ItemDoModelo[] basicos = [.. mesclados.Where(i => ConjuntoBasicoDaInscricao.Dados.Contains(i.DadoCodigo))
            .Select((item, indice) => leitor.LerItem(item, $"itens[{indice}]", new LugarDoCampo(indice))!)];
        recusas.Recusas.Should().BeEmpty();
        ConteudoDoModelo gravado = new(null, [], basicos, [], [], []);
        ConteudoDoModelo lido = ConteudoDoModeloJson.Desserializar(ConteudoDoModeloJson.Serializar(gravado));
        QuantidadesDosDadosCitados quantidades = new(lido.DadosCitadosNasCondicoes().ToDictionary(static codigo => codigo, static _ => QuantidadeDeValores.ValorUnico, StringComparer.Ordinal));
        return [.. lido.ToDto(quantidades).Itens.Select(static item => LerParaEscrita(JsonSerializer.SerializeToNode(item)!))];
    }

    private static DadoColetadoInput LerParaEscrita(JsonNode node)
    {
        ReduzirCodigos(node);
        return node.Deserialize<DadoColetadoInput>()!;
    }

    private static void ReduzirCodigos(JsonNode node)
    {
        if (node is JsonObject objeto)
        {
            foreach (KeyValuePair<string, JsonNode?> propriedade in objeto.ToArray())
            {
                if (propriedade.Value is JsonObject codigo && codigo.TryGetPropertyValue("Codigo", out JsonNode? valor) && codigo.ContainsKey("Rotulo"))
                    objeto[propriedade.Key] = valor!.DeepClone();
                else if (propriedade.Value is { } filho) ReduzirCodigos(filho);
            }
        }
        else if (node is JsonArray array)
        {
            foreach (JsonNode? filho in array.Where(static filho => filho is not null)) ReduzirCodigos(filho!);
        }
    }

    private static ConteudoDoModeloInput LerConteudo(ComandoDaSemente modelo)
    {
        Match json = Regex.Match(modelo.Texto, @"'(?<json>(?:''|[^'])*)'::jsonb", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        json.Success.Should().BeTrue($"o modelo {modelo.Item!.Codigo} deve conter JSON");
        return ConteudoDoModeloJson.Desserializar(json.Groups["json"].Value.Replace("''", "'", StringComparison.Ordinal)).ParaEntrada();
    }

    private static IEnumerable<string> RecusasDoModelo(ComandoDaSemente modelo)
    {
        ConteudoDoModeloInput conteudo = LerConteudo(modelo);
        (_, _, List<FieldError> erros) = ConjuntoBasicoDaInscricao.MesclarItens(conteudo.Itens!, conteudo.Grupos ?? []);
        return erros.Select(e => $"{modelo.Item!.Codigo}: {e}");
    }
}
