namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A resolução dos dados citados sobre muitas inscrições: a versão fixada é lida uma vez, as respostas das inscrições dela
/// são lidas juntas, em partes, e a versão que não se lê recusa só as inscrições dela.
/// </summary>
public sealed class ResolucaoDosDadosDasInscricoesTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();
    private readonly List<IReadOnlyCollection<Guid>> _leituras = [];

    [Fact(DisplayName = "Inscrições da mesma versão com cursos diferentes: a versão é lida uma vez, e as respostas, numa leitura só")]
    public async Task MesmaVersaoComOpcoesDiferentes_UmaLeitura()
    {
        await PrepararAsync();
        InscricaoNaVersaoFixada[] inscricoes = [.. Enumerable.Range(0, 5).Select(_ => Inscricao(_cenario.VersaoId))];

        int leiturasDaVersao = await _cenario.LeiturasDaVersaoAsync(async () => await ResolverAsync(inscricoes));

        leiturasDaVersao.Should().Be(1);
        _leituras.Should().ContainSingle().Which.Should().BeEquivalentTo(inscricoes.Select(static i => i.Id));
    }

    [Fact(DisplayName = "Mais inscrições que o limite de uma leitura: lê em partes e nenhuma se perde nem se repete")]
    public async Task MaisInscricoesQueUmaLeitura_LeEmPartes()
    {
        await PrepararAsync();
        InscricaoNaVersaoFixada[] inscricoes = [.. Enumerable.Range(0, ResolucaoDosDadosDasInscricoes.InscricoesPorLeitura + 1).Select(_ => Inscricao(_cenario.VersaoId))];

        Dictionary<Guid, Result<DadosResolvidosDaInscricao>> resolvidos = await ResolverAsync(inscricoes);

        _leituras.Select(static ids => ids.Count).Should().Equal(ResolucaoDosDadosDasInscricoes.InscricoesPorLeitura, 1);
        _leituras.SelectMany(static ids => ids).Should().OnlyHaveUniqueItems();
        resolvidos.Keys.Should().BeEquivalentTo(inscricoes.Select(static i => i.Id));
        resolvidos.Values.Should().OnlyContain(static r => r.IsSuccess);
    }

    [Fact(DisplayName = "A versão que não se lê recusa só as inscrições fixadas nela, sem ler as respostas delas")]
    public async Task VersaoAusente_RecusaSoAsDela()
    {
        await PrepararAsync();
        InscricaoNaVersaoFixada lida = Inscricao(_cenario.VersaoId);
        InscricaoNaVersaoFixada recusada = Inscricao(Guid.CreateVersion7());

        Dictionary<Guid, Result<DadosResolvidosDaInscricao>> resolvidos = await ResolverAsync([recusada, lida]);

        resolvidos[recusada.Id].IsFailure.Should().BeTrue();
        resolvidos[lida.Id].IsSuccess.Should().BeTrue();
        _leituras.Should().ContainSingle().Which.Should().Equal(lida.Id);
    }

    [Fact(DisplayName = "A inscrição pedida que a leitura não devolve interrompe a resolução, e nunca é omitida")]
    public async Task InscricaoNaoLida_Interrompe()
    {
        await PrepararAsync();
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<RespostasLidas>)[]);

        Func<Task> resolver = () => ResolverAsync([Inscricao(_cenario.VersaoId)]);

        await resolver.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "O dado que a versão fixada não tem fica indeterminado, e não como pergunta sem resposta")]
    public async Task DadoQueAVersaoNaoTem_Indeterminado()
    {
        await PrepararAsync();
        InscricaoNaVersaoFixada inscricao = Inscricao(_cenario.VersaoId);

        DadosResolvidosDaInscricao resolvidos = (await ResolverAsync([inscricao]))[inscricao.Id].Value!;

        resolvidos.Dados["PERGUNTA_NOVA"].Should().Be(Regras.ValueObjects.DadoResolvido.Indeterminado());
        resolvidos.ToString().Should().Be(nameof(DadosResolvidosDaInscricao));
    }

    [Fact(DisplayName = "A união dos pedidos junta os dados e, de cada grupo, os subitens")]
    public void Unir_JuntaDadosESubitensDoMesmoGrupo()
    {
        RespostasPedidas primeiro = new(new HashSet<string> { "A", "B" }, new Dictionary<string, IReadOnlySet<string>> { ["FAMILIA"] = new HashSet<string> { "X" } });
        RespostasPedidas segundo = new(new HashSet<string> { "B", "C" }, new Dictionary<string, IReadOnlySet<string>>
        {
            ["FAMILIA"] = new HashSet<string> { "X", "Y" },
            ["BENS"] = new HashSet<string> { "Z" },
        });

        RespostasPedidas uniao = RespostasPedidas.Unir([primeiro, segundo]);

        uniao.Dados.Should().BeEquivalentTo(["A", "B", "C"]);
        uniao.SubitensPorGrupo.Keys.Should().BeEquivalentTo(["FAMILIA", "BENS"]);
        uniao.SubitensPorGrupo["FAMILIA"].Should().BeEquivalentTo(["X", "Y"]);
        uniao.SubitensPorGrupo["BENS"].Should().BeEquivalentTo(["Z"]);
    }

    private async Task PrepararAsync()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(CenarioDaApuracaoDaHomologacao.Alternativa(
            CenarioDaApuracaoDaHomologacao.Condicao(2024))), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        _cenario.LeitorDasRespostas.LerAsync(Arg.Do<IReadOnlyCollection<Guid>>(_leituras.Add), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(Lida)]);
    }

    private async Task<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> ResolverAsync(InscricaoNaVersaoFixada[] inscricoes) =>
        (await _cenario.Resolucao().ResolverAsync(new(_cenario.ProcessoId, _cenario.NumeroDaVersao, ["PERGUNTA_NOVA"], inscricoes), CancellationToken.None)).Value!;

    private static InscricaoNaVersaoFixada Inscricao(Guid versao) =>
        new(Guid.CreateVersion7(), versao, Guid.CreateVersion7(), null, CenarioDosProdutosPrevistos.Agora);

    private RespostasLidas Lida(Guid id) => new(id, 1, FormularioDaInscricao.Reidratar(_cenario.VersaoId,
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio));
}
