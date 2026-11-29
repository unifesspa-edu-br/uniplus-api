namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O recurso da etapa no documento congelado guarda a regra, os parâmetros, o resultado preliminar de referência e os
/// procedimentos, e nada sobre o evento que inicia o prazo: ele corre sempre da divulgação do resultado preliminar.
/// </summary>
public sealed class RecursoDaEtapaNoEnvelopeTests
{
    private static readonly Guid ResultadoPreliminar = Guid.Parse("0197a0c1-0000-7000-8000-000000000001");

    private static RecursoDaEtapa Recurso() => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with { FormularioCodigo = "RECURSO" },
        ResultadoPreliminar).Value!;

    // A leitura recebe o documento congelado já gravado em texto, onde o identificador é cadeia de caracteres;
    // passar pelo texto reproduz esse caminho em vez de entregar o nó em memória da escrita.
    private static JsonObject EtapaCom(JsonObject recurso) =>
        JsonNode.Parse(new JsonObject { ["recursos"] = new JsonArray(recurso) }.ToJsonString())!.AsObject();

    [Fact(DisplayName = "O recurso da etapa sai no documento congelado só com a regra, os parâmetros, a publicação de referência e os procedimentos")]
    public void SerializarRecurso_NaoGravaOEventoQueIniciaOPrazo() =>
        SerializacaoDasEtapas.SerializarRecurso(Recurso()).Select(static campo => campo.Key)
            .Should().Equal("regra", "parametros", "publicacaoDeReferenciaId", "procedimentos");

    [Fact(DisplayName = "O recurso da etapa lido do documento congelado volta com a mesma publicação de referência")]
    public void Ler_RecursoGravado_VoltaComAPublicacaoDeReferencia()
    {
        LeitorEnvelope leitor = new();

        List<RecursoDaEtapa>? lidos = LeituraDosRecursosDaEtapa.Ler(leitor, EtapaCom(SerializacaoDasEtapas.SerializarRecurso(Recurso())), "etapas[0]");

        leitor.Falhou.Should().BeFalse();
        lidos!.Single().ProdutoAncoraId.Should().Be(ResultadoPreliminar);
        lidos!.Single().Parametros.FormularioCodigo!.Valor.Should().Be("RECURSO");
    }

    [Fact]
    public void Ler_RecursoSemFormulario_RecusaDocumento()
    {
        JsonObject recurso = SerializacaoDasEtapas.SerializarRecurso(Recurso());
        recurso["parametros"]!.AsObject().Remove("formularioCodigo");
        LeitorEnvelope leitor = new();

        LeituraDosRecursosDaEtapa.Ler(leitor, EtapaCom(recurso), "etapas[0]");

        leitor.Falhou.Should().BeTrue();
    }

    [Fact]
    public void EntradaDoPreliminar_FormularioAlterado_MudaResumo()
    {
        EtapaProcesso etapa = CronogramaComPreliminaresDeTeste.Etapa();
        Guid id = etapa.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar).Id;
        etapa.DefinirRecursos([RecursoComFormulario(id, "RECURSO_A")]).IsSuccess.Should().BeTrue();
        EntradaDoPreliminar anterior = etapa.EntradaDoPreliminar();

        etapa.DefinirRecursos([RecursoComFormulario(id, "RECURSO_B")]).IsSuccess.Should().BeTrue();

        etapa.EntradaDoPreliminar().Should().NotBe(anterior);
    }

    private static RecursoDaEtapa RecursoComFormulario(Guid id, string codigo) => RecursoDaEtapa.Criar(
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64)),
        ParametrosDoRecursoDeTeste.Declarados() with { FormularioCodigo = codigo }, id).Value!;

    [Fact(DisplayName = "A leitura do documento congelado recusa o recurso com a chave do evento que inicia o prazo, que não existe mais")]
    public void Ler_RecursoComEventoQueIniciaOPrazo_RecusaAChaveDesconhecida()
    {
        JsonObject recurso = SerializacaoDasEtapas.SerializarRecurso(Recurso());
        recurso["eventoInicialDoPrazo"] = "PUBLICACAO_DO_ATO";
        LeitorEnvelope leitor = new();

        List<RecursoDaEtapa>? lidos = LeituraDosRecursosDaEtapa.Ler(leitor, EtapaCom(recurso), "etapas[0]");

        lidos.Should().BeNull();
        leitor.Erro.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        leitor.Erro.Message.Should().Contain("etapas[0].recursos[0]").And.Contain("eventoInicialDoPrazo");
    }
}
