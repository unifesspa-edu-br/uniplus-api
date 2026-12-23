namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>O que a lista dos atos e a consulta de um ato entregam a quem acompanha o processo, a quem só publica numa fase e a quem não alcança nada.</summary>
public sealed class AlcanceNasConsultasDosAtosTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly AtoDoProcesso _edital;
    private readonly AtoDoProcesso _doCeps;
    private readonly AtoDoProcesso _daCga;

    public AlcanceNasConsultasDosAtosTests()
    {
        ProdutoDaFase itemDoCeps = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase itemDaCga = ProdutoDaFase.Criar(OutraMateria, null);
        _cenario.Cronograma(
        [
            FaseDaUnidade(UnidadesDeTeste.Ceps, Guid.CreateVersion7(), "INSCRICAO", 1, itemDoCeps),
            FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 2, itemDaCga),
        ], []);
        _edital = _cenario.Publicar("EDITAL_ABERTURA", produtoId: null);
        _doCeps = _cenario.Publicar(Materia, itemDoCeps.Id);
        _daCga = _cenario.Publicar(OutraMateria, itemDaCga.Id);
        _cenario.Atos.ObterComAnexosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => _cenario.AtosDoProcesso.SingleOrDefault(a => a.Id == chamada.Arg<Guid>()));
    }

    [Fact(DisplayName = "Quem acompanha o processo recebe todos os atos, na ordem do registro e com os campos de sempre, e publicar numa fase nada muda")]
    public async Task Dona_RecebeTodosComOsMesmosCampos()
    {
        string resposta = JsonSerializer.Serialize((await ListarAsync()).Value!.Items, JsonSerializerOptions.Web);
        _cenario.Acesso.QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);
        string publicandoNaCga = JsonSerializer.Serialize((await ListarAsync()).Value!.Items, JsonSerializerOptions.Web);

        publicandoNaCga.Should().Be(resposta);
        JsonArray atos = JsonNode.Parse(resposta)!.AsArray();
        atos.Select(static a => a!["id"]!.GetValue<Guid>()).Should().Equal(_edital.Id, _doCeps.Id, _daCga.Id);
        atos.Should().AllSatisfy(static a => a!.AsObject().Select(static campo => campo.Key).Should().BeEquivalentTo(
            "id", "tipoCodigo", "tipoNome", "numero", "dataDoAto", "publicadoEm", "assinante", "atoCorrigidoId", "motivoDaCorrecao", "cicloDoItem",
            "publicacaoSubstituidaId", "politicaDeDivulgacaoConfirmada", "documentoPrincipal", "anexos", "corrigidaPor", "substituidaPor"));
    }

    [Fact(DisplayName = "Quem acompanha o processo consulta qualquer ato, igual ao da lista")]
    public async Task Dona_ConsultaQualquerAto()
    {
        AtoDoProcessoDto[] daLista = [.. (await ListarAsync()).Value!.Items];

        foreach (AtoDoProcessoDto ato in daLista)
        {
            (await ObterAsync(ato.Id)).Value.Should().BeEquivalentTo(ato);
        }
    }

    [Fact(DisplayName = "Quem só publica na unidade de uma fase recebe só os atos dela, e só os documentos deles são lidos")]
    public async Task UnidadeDaFase_RecebeSoOsAtosDela()
    {
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        (await ListarAsync()).Value!.Items.Should().ContainSingle().Which.Id.Should().Be(_daCga.Id);
        (await ObterAsync(_daCga.Id)).Value!.Id.Should().Be(_daCga.Id);

        await _cenario.Documentos.DidNotReceive().ListarDoProcessoAsync(
            Arg.Any<Guid>(), Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Any(id => id != _daCga.DocumentoPrincipalId)), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A fase alcançada que ainda não publicou nada dá a lista vazia, e não a recusa")]
    public async Task UnidadeDaFase_SemAtos_ListaVazia()
    {
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);
        _cenario.AtosDoProcesso.Remove(_daCga);

        (await ListarAsync()).Value!.Items.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem não alcança fase alguma recebe na lista a recusa do processo inexistente, com as negativas registradas e sem ler os atos")]
    public async Task SemAlcance_ListaRecusadaAntesDeLer()
    {
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado);

        (await ListarAsync()).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());

        _cenario.Acesso.Registrados.Should().HaveCount(3).And.OnlyContain(static r => !r.Permitido);
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
        _cenario.Documentos.ReceivedCalls().Should().BeEmpty();
        _cenario.Certames.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "O ato que a pessoa não alcança responde igual ao inexistente, com a negativa registrada e sem ler os documentos")]
    public async Task SemAlcance_AtoIgualAoInexistente()
    {
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        foreach (Guid atoId in new[] { _doCeps.Id, _edital.Id, Guid.CreateVersion7() })
        {
            (await ObterAsync(atoId)).Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado());
        }

        _cenario.Acesso.Registrados.Should().HaveCount(4, "a unidade dona nas três consultas e a da fase no ato que é de uma fase");
        _cenario.Documentos.ReceivedCalls().Should().BeEmpty();
    }

    private Task<Result<ListarAtosDoProcessoResult>> ListarAsync() => ListarAtosDoProcessoQueryHandler.Handle(
        new(_cenario.ProcessoId), _cenario.Acesso.Servico(), _cenario.Atos, _cenario.Documentos, _cenario.Certames, CancellationToken.None);

    private Task<Result<AtoDoProcessoDto>> ObterAsync(Guid atoId) => ObterAtoDoProcessoQueryHandler.Handle(
        new(_cenario.ProcessoId, atoId), _cenario.Acesso.Servico(), _cenario.Atos, _cenario.Documentos, _cenario.Certames, CancellationToken.None);
}
