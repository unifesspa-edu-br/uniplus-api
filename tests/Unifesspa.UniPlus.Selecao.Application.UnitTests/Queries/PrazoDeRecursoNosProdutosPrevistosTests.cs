namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDosProdutosPrevistos;

/// <summary>A consulta mostra o prazo gravado com a publicação, sem calcular nada.</summary>
public sealed class PrazoDeRecursoNosProdutosPrevistosTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();

    [Fact(DisplayName = "O preliminar publicado mostra o prazo gravado com o ato, e o definitivo não mostra nenhum")]
    public async Task PreliminarPublicado_MostraOPrazoGravado()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("HOMOLOGACAO", 1, preliminar, definitivo)]);
        AtoDoProcesso ato = _cenario.Publicar(Materia, preliminar.Id);
        PrazoDeRecurso prazo = PrazoDo(ato);
        Gravados(prazo);

        (await _cenario.ItemDaFase(preliminar.Id)).PrazoDeRecurso.Should().Be(Mostrado(prazo));
        (await _cenario.ItemDaFase(definitivo.Id)).PrazoDeRecurso.Should().BeNull();
    }

    [Fact(DisplayName = "O preliminar publicado sem prazo gravado mostra nulo, e não um prazo calculado na hora")]
    public async Task PreliminarSemPrazoGravado_MostraNulo()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma([Fase("HOMOLOGACAO", 1, preliminar)]);
        _cenario.Publicar(Materia, preliminar.Id);
        Gravados();

        (await _cenario.ItemDaFase(preliminar.Id)).PrazoDeRecurso.Should().BeNull();
    }

    [Fact(DisplayName = "O preliminar corrigido continua mostrando o prazo aberto pela publicação original")]
    public async Task PreliminarCorrigido_MostraOPrazoDoAtoOriginal()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma([Fase("HOMOLOGACAO", 1, preliminar)]);
        AtoDoProcesso original = _cenario.Publicar(Materia, preliminar.Id);
        _cenario.Publicar(Materia, preliminar.Id, corrige: original.Id);
        PrazoDeRecurso prazo = PrazoDo(original);
        Gravados(prazo);

        (await _cenario.ItemDaFase(preliminar.Id)).PrazoDeRecurso.Should().Be(Mostrado(prazo));
    }

    [Fact(DisplayName = "O ciclo novo ainda sem publicação mostra nulo, e não o prazo do ciclo anterior")]
    public async Task CicloNovoSemPublicacao_MostraNulo()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma([Fase("HOMOLOGACAO", 1, preliminar)]);
        AtoDoProcesso doCicloAnterior = _cenario.Publicar(Materia, preliminar.Id);
        ProdutoPrevistoDto item = await ProjetarNoSegundoCicloAsync(preliminar, doCicloAnterior);

        item.Ciclo.Should().Be(2);
        item.PrazoDeRecurso.Should().BeNull();
    }

    [Fact(DisplayName = "Sem o fuso institucional, a consulta devolve esse erro antes de ler o processo")]
    public async Task FusoIndisponivel_DevolveOErroSemLerOProcesso()
    {
        DomainError erro = new("ProcessoSeletivo.FusoInstitucionalNaoReconhecido", "O fuso institucional não é reconhecido.");
        _cenario.FusoIndisponivel(erro);
        _cenario.Processos.ClearReceivedCalls();

        (await _cenario.Consultar()).Error.Should().Be(erro);
        _cenario.Processos.ReceivedCalls().Should().BeEmpty();
    }

    private async Task<ProdutoPrevistoDto> ProjetarNoSegundoCicloAsync(ProdutoDaFase preliminar, AtoDoProcesso doCicloAnterior)
    {
        CiclosDosItensDoEdital ciclos = new(
            CadeiasDosProdutosPrevistos.De(_cenario.AtosDoProcesso), [new(_cenario.ItensDoCronograma[preliminar.Id], 1)]);
        RecursosContraOsPreliminares recursos = new(
            new Dictionary<Guid, PrazoDeRecurso> { [doCicloAnterior.Id] = PrazoDo(doCicloAnterior) }, new HashSet<Guid>(), new Dictionary<Guid, int>(), Agora);

        return ProjecaoDosProdutosPrevistos.Projetar(
            new(CenarioDosProdutosPrevistos.NomeDoProcesso, await _cenario.VigenteAsync(), ciclos, new HashSet<string>([Materia]), static _ => null!, recursos, new HashSet<Guid>(), static _ => null),
            new(AlcancaOProcessoInteiro: true, [], [])).Fases.Single().Produtos.Single();
    }

    private static PrazoDeRecurso PrazoDo(AtoDoProcesso ato) => PrazoDeRecurso.Abrir(
        ato, Guid.CreateVersion7(), new PeriodoDoPrazoDeRecurso(ato.PublicadoEm, ato.PublicadoEm.AddHours(10), ato.PublicadoEm.AddHours(58)));

    private static PrazoDeRecursoAbertoDto Mostrado(PrazoDeRecurso prazo) =>
        new(prazo.InicioDaAdmissao, prazo.InicioDaContagem, prazo.FimExclusivo);

    private void Gravados(params PrazoDeRecurso[] prazos) =>
        _cenario.Prazos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(prazos);
}
