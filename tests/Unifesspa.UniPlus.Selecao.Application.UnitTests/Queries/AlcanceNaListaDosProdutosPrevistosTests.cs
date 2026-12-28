namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>O que a lista dos itens previstos entrega a quem acompanha o processo, a quem só publica numa fase e a quem não alcança nada.</summary>
public sealed class AlcanceNaListaDosProdutosPrevistosTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _itemDoCeps = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaFase _itemDaCga = ProdutoDaFase.Criar(OutraMateria, null);
    private readonly ProdutoDaEtapa _itemDaEtapaDaCga = ProdutoDaEtapa.Criar(Materia, null);
    private readonly ProdutoDaEtapa _itemDaEtapaSemFase = ProdutoDaEtapa.Criar(OutraMateria, null);

    public AlcanceNaListaDosProdutosPrevistosTests()
    {
        _cenario.Cronograma(
            [
                FaseDaUnidade(UnidadesDeTeste.Ceps, Guid.CreateVersion7(), "INSCRICAO", 1, _itemDoCeps),
                FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 2, _itemDaCga),
                FaseDaUnidade(null, Guid.CreateVersion7(), "MATRICULA", 3),
            ],
            [Etapa("Análise documental", "HABILITACAO", _itemDaEtapaDaCga), Etapa("Entrevista", null, _itemDaEtapaSemFase)]);
        _cenario.Publicar(Materia, _itemDoCeps.Id);
    }

    [Fact(DisplayName = "Quem acompanha o processo recebe todas as fases, etapas e itens que a versão declara, com os campos de sempre e os dois novos da fase")]
    public async Task Dona_RecebeTudoComOsMesmosCampos()
    {
        JsonObject resposta = await RespostaAsync();

        Campos(resposta).Should().Equal("nomeDoProcesso", "numeroDaVersao", "politicaDeDivulgacao", "fases", "etapasSemFase");
        resposta["fases"]!.AsArray().Select(static f => f!["codigo"]!.GetValue<string>()).Should().Equal("INSCRICAO", "HABILITACAO", "MATRICULA");
        resposta["fases"]!.AsArray().Should().AllSatisfy(static f => Campos(f!.AsObject()).Should().Equal(
            "id", "codigo", "ordem", "produtos", "etapas", "unidadeResponsavel", "temPermissaoParaPublicar", "inicioDaFase"));
        resposta["fases"]!.AsArray().Should().AllSatisfy(static f => f!["inicioDaFase"]!.GetValue<DateTimeOffset>().Should().Be(Agora));
        JsonObject etapaSemFase = resposta["etapasSemFase"]!.AsArray().Should().ContainSingle().Subject!.AsObject();
        Campos(etapaSemFase).Should().Equal("id", "nome", "ordem", "produtos");
        Itens(resposta).Should().BeEquivalentTo([_itemDoCeps.Id, _itemDaCga.Id, _itemDaEtapaDaCga.Id, _itemDaEtapaSemFase.Id]);
    }

    [Fact(DisplayName = "Cada item da resposta de quem acompanha o processo tem os campos de sempre, e o publicado traz o ato")]
    public async Task Dona_ItemComOsMesmosCampos()
    {
        JsonObject item = (await RespostaAsync())["fases"]![0]!["produtos"]![0]!.AsObject();

        Campos(item).Should().Equal(
            "id", "tipoCodigo", "tipoNome", "papel", "situacao", "ciclo", "ato", "publicacoesAnteriores", "correcoes", "podePublicar", "impedimento",
            "cicloNovoNaRetificacao", "prazoDeRecurso", "decideClassificacao",
            "publicadoComCalculo", "avisoAntesDePublicar", "prazoPrevistoDoRecurso", "cabeRecurso");
        item["situacao"]!["codigo"]!.GetValue<string>().Should().Be("PUBLICADO");
        item["ato"]!["id"]!.GetValue<Guid>().Should().Be(_cenario.AtosDoProcesso.Single().Id);
        item["prazoPrevistoDoRecurso"].Should().BeNull();
        item["cabeRecurso"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact(DisplayName = "Quem só publica numa fase lê os documentos da cadeia dela, e não os das publicações das outras")]
    public async Task UnidadeDaFase_LeSoOsDocumentosDaCadeiaDaFaseDela()
    {
        AtoDoProcesso doCeps = _cenario.AtosDoProcesso.Single();
        AtoDoProcesso correcaoSemItem = _cenario.Publicar(Materia, null, corrige: doCeps.Id);
        _cenario.Publicar(OutraMateria, _itemDaCga.Id);
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Ceps.OrigemId);

        JsonObject item = (await RespostaAsync())["fases"]![0]!["produtos"]![0]!.AsObject();

        item["correcoes"]!.AsArray().Should().ContainSingle().Which!["id"]!.GetValue<Guid>().Should().Be(correcaoSemItem.Id);
        await _cenario.Documentos.Received(1).ListarDoProcessoAsync(
            _cenario.ProcessoId,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Order().SequenceEqual(
                new[] { doCeps.DocumentoPrincipalId, correcaoSemItem.DocumentoPrincipalId }.Order())),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Para quem acompanha o processo, publicar numa fase só muda a indicação da permissão naquela fase")]
    public async Task Dona_PublicarNaFaseSoMudaAIndicacao()
    {
        JsonObject semPublicar = await RespostaAsync();
        _cenario.Acesso.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);
        JsonObject publicandoNaCga = await RespostaAsync();

        semPublicar["fases"]!.AsArray().Select(static f => f!["temPermissaoParaPublicar"]!.GetValue<bool>()).Should().Equal(false, false, false);
        publicandoNaCga["fases"]!.AsArray().Select(static f => f!["temPermissaoParaPublicar"]!.GetValue<bool>()).Should().Equal(false, true, false);
        publicandoNaCga["fases"]![1]!["temPermissaoParaPublicar"] = false;
        publicandoNaCga.ToJsonString().Should().Be(semPublicar.ToJsonString());
    }

    [Fact(DisplayName = "A unidade responsável da fase é a que a versão publicada registrou, e vem nula quando ela não a declara")]
    public async Task UnidadeResponsavel_DaVersaoPublicada()
    {
        IReadOnlyList<FaseComProdutosPrevistosDto> fases = (await _cenario.Consultar()).Value!.Fases;

        fases.Select(static f => f.UnidadeResponsavel).Should().Equal(
            new UnidadeResponsavelDto(UnidadesDeTeste.Ceps.OrigemId, UnidadesDeTeste.Ceps.Sigla, UnidadesDeTeste.Ceps.Nome),
            new UnidadeResponsavelDto(UnidadesDeTeste.Cga.OrigemId, UnidadesDeTeste.Cga.Sigla, UnidadesDeTeste.Cga.Nome),
            null);
    }

    [Fact(DisplayName = "Quem só publica na unidade de uma fase recebe só essa fase, com as etapas dela e igual à que a unidade dona vê")]
    public async Task UnidadeDaFase_RecebeSoAFaseDela()
    {
        _cenario.Acesso.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);
        string faseVistaPelaDona = (await RespostaAsync())["fases"]![1]!.ToJsonString();
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado);

        JsonObject resposta = await RespostaAsync();

        resposta["fases"]!.AsArray().Should().ContainSingle().Which!.ToJsonString().Should().Be(faseVistaPelaDona);
        resposta["etapasSemFase"]!.AsArray().Should().BeEmpty();
        Itens(resposta).Should().BeEquivalentTo([_itemDaCga.Id, _itemDaEtapaDaCga.Id]);
    }

    [Fact(DisplayName = "Quem não alcança fase alguma recebe a recusa do processo inexistente, antes de ler a configuração, os atos e os documentos")]
    public async Task SemAlcance_RecusaAntesDeLer()
    {
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado);

        Result<ProdutosPrevistosDoProcessoDto> resultado = await _cenario.Consultar();

        resultado.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        _cenario.Acesso.Registrados.Should().HaveCount(5, "a unidade dona e, em cada fase com unidade, publicar e consultar a classificação")
            .And.OnlyContain(static r => !r.Permitido);
        _cenario.Processos.ReceivedCalls().Should().BeEmpty();
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
        _cenario.Documentos.ReceivedCalls().Should().BeEmpty();
    }

    private async Task<JsonObject> RespostaAsync() =>
        JsonSerializer.SerializeToNode((await _cenario.Consultar()).Value, JsonSerializerOptions.Web)!.AsObject();

    private static IEnumerable<string> Campos(JsonObject objeto) => objeto.Select(static campo => campo.Key);

    private static IEnumerable<Guid> Itens(JsonObject resposta) =>
        resposta["fases"]!.AsArray().SelectMany(static f => f!["etapas"]!.AsArray()).Concat(resposta["fases"]!.AsArray())
            .Concat(resposta["etapasSemFase"]!.AsArray())
            .SelectMany(static lugar => lugar!["produtos"]!.AsArray()).Select(static p => p!["id"]!.GetValue<Guid>());
}
