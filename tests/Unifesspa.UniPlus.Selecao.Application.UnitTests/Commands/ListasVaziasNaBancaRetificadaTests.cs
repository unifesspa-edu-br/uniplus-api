namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaRetificacaoDeBancaMantida;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class ListasVaziasNaBancaRetificadaTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Retificar_ListaNaBanca_ExigeParNaBase(bool naEtapa, bool gravada)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        PrepararIdentidade(cenario, naEtapa, gravada);
        ProcessoSeletivo copia = NovoProcessoConforme();
        if (gravada) copia.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        cenario.ComConfiguracaoPublicadaDe(copia);
        JsonObject anterior = DocumentoComItem(cenario, naEtapa, gravada);
        JsonObject enviado = DocumentoComItem(cenario, naEtapa, true);
        Banca(enviado, naEtapa)["itensDeConferencia"]![0]!["texto"] = "Texto novo";
        (Result resposta, _) = await Retificar(cenario, anterior, enviado);
        if (gravada) resposta.IsSuccess.Should().BeTrue(string.Join("; ", resposta.Errors.Select(e => e.Error.Message)));
        else resposta.Errors.Should().Contain(e => e.Field!.EndsWith("itensDeConferencia/0/condicoes/0/0/valor", StringComparison.Ordinal) && e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Retificar_ParAlteradoNaBanca_Recusa(bool naEtapa, bool trocarDado)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBancasExistentes();
        PrepararIdentidade(cenario, naEtapa, true);
        ProcessoSeletivo copia = NovoProcessoConforme();
        copia.Etapas.Single().DefinirCondicaoDoPublico(Predicado());
        cenario.ComConfiguracaoPublicadaDe(copia);
        JsonObject anterior = DocumentoComItem(cenario, naEtapa, true);
        JsonObject enviado = anterior.DeepClone().AsObject();
        JsonNode condicao = Banca(enviado, naEtapa)["itensDeConferencia"]![0]!["condicoes"]![0]![0]!;
        condicao[trocarDado ? "codigoDoDado" : "operador"] = trocarDado ? "MODALIDADE" : "ALGUM_DE";
        Banca(enviado, naEtapa)["itensDeConferencia"]![0]!["texto"] = "Texto novo";
        (Result resposta, _) = await Retificar(cenario, anterior, enviado);
        resposta.Errors.Should().Contain(e => e.Error.Message.Contains("Informe ao menos um valor.", StringComparison.Ordinal));
    }

    private static void PrepararIdentidade(CenarioDeRetificacaoPublicada cenario, bool naEtapa, bool gravada)
    {
        string chave = ChaveDaBanca(cenario, naEtapa);
        IdentidadeDaBanca identidade = cenario.Processo.IdentidadesDasBancas.Single(b => b.Chave.Valor == chave);
        identidade.ConciliarDeclaracao(identidade.ComoDeclarada() with { Itens = [ItemDeConferencia.Criar(ChaveLocal.Criar("documento").Value, "Texto anterior", 1, gravada ? Predicado() : null)] });
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas([(0, Condicao())]).Value!;

    private static CondicaoDnf Condicao() => CondicaoDnf.Criar("COR_RACA", Operador.NenhumDe, JsonSerializer.SerializeToElement(Array.Empty<string>())).Value!;

    private static JsonObject DocumentoComItem(CenarioDeRetificacaoPublicada cenario, bool naEtapa, bool condicao)
    {
        JsonObject documento = Documento(cenario);
        Banca(documento, naEtapa)["itensDeConferencia"] = JsonNode.Parse(condicao
            ? """[{"chave":"documento","texto":"Texto anterior","condicoes":[[{"codigoDoDado":"COR_RACA","operador":"NENHUM_DE","valor":[]}]]}]"""
            : """[{"chave":"documento","texto":"Texto anterior"}]""");
        return documento;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> Retificar(CenarioDeRetificacaoPublicada cenario, JsonObject anterior, JsonObject enviado)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Retificação",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, anterior);
    }
}
