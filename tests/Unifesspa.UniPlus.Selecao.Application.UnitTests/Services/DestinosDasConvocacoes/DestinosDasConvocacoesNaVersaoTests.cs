namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DestinosDasConvocacoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.BancasDaChamadaDeTeste;

/// <summary>
/// As bancas de cada convocação numa fase com quatro etapas: a conferência e a análise recebem todos; a da autodeclaração, só
/// quem foi convocado como preto, pardo ou indígena e se declarou preto ou pardo; a da deficiência, só a modalidade dela.
/// </summary>
public sealed class DestinosDasConvocacoesNaVersaoTests
{
    private static readonly string[] Todas = ["AC", "LB_PPI", "LI_PPI", "LB_PCD"];
    private static readonly string[] Ppi = ["LB_PPI", "LI_PPI"];

    private readonly CenarioDosDestinos _cenario = new();
    private readonly BancaDaEtapa _conferencia = Banca("conferencia", TipoDeBanca.PreAnaliseDocumental, PapelDaBanca.ConfereEPedeReenvio);
    private readonly BancaDaEtapa _analise = Banca("analise", TipoDeBanca.AnaliseDocumental);
    private readonly BancaDaEtapa _autodeclaracaoA = Banca("autodeclaracao_a", TipoDeBanca.Heteroidentificacao);
    private readonly BancaDaEtapa _autodeclaracaoB = Banca("autodeclaracao_b", TipoDeBanca.Heteroidentificacao);
    private readonly BancaDaEtapa _deficiencia = Banca("deficiencia", TipoDeBanca.AvaliacaoBiopsicossocial);
    private readonly Dictionary<string, string[]?> _atende = new()
    {
        ["conferencia"] = Todas,
        ["analise"] = Todas,
        ["autodeclaracao_a"] = Ppi,
        ["autodeclaracao_b"] = Ppi,
        ["deficiencia"] = ["LB_PCD"],
        ["recursos_da_fase"] = Todas,
        ["recursos"] = Todas,
        ["importacao"] = Todas,
    };

    [Theory(DisplayName = "Quem se declarou indígena não vai à banca da autodeclaração, e segue na conferência e na análise")]
    [InlineData("LB_PPI")]
    [InlineData("LI_PPI")]
    public async Task Indigena_SegueSoNasDemaisEtapas(string modalidade)
    {
        Guid versao = Publicar();

        (await _cenario.BancasDeAsync(versao, _cenario.Enviar(versao, "INDIGENA"), modalidade)).Should().Equal(_conferencia.Id, _analise.Id);
    }

    [Theory(DisplayName = "Quem se declarou preto ou pardo e foi convocado por essa cota vai também à banca da autodeclaração")]
    [InlineData("LB_PPI", "PRETA")]
    [InlineData("LI_PPI", "PARDA")]
    public async Task PretoOuPardo_VaiABancaDaAutodeclaracao(string modalidade, string corOuRaca)
    {
        Guid versao = Publicar();

        (await _cenario.BancasDeAsync(versao, _cenario.Enviar(versao, corOuRaca), modalidade)).Should().Equal(_conferencia.Id, _analise.Id, _autodeclaracaoA.Id);
    }

    [Fact(DisplayName = "A modalidade que decide sozinha dispensa a leitura das respostas e das inscrições")]
    public async Task ModalidadeQueDecideSozinha_NaoLeRespostas()
    {
        Guid versao = Publicar();
        Guid pretaNaAmpla = _cenario.Enviar(versao, "PRETA");
        Guid comDeficiencia = _cenario.Enviar(versao, "BRANCA");

        IReadOnlyList<DestinoDaConvocacao> destinos = (await _cenario.CalcularAsync(versao, (pretaNaAmpla, 1, "AC"), (comDeficiencia, 1, "LB_PCD"))).Value!;

        destinos[0].Bancas.Should().Equal(_conferencia.Id, _analise.Id);
        destinos[1].Bancas.Should().Equal(_conferencia.Id, _analise.Id, _deficiencia.Id);
        await _cenario.Respostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
    }

    [Fact(DisplayName = "Só se leem as respostas de quem a modalidade não decide, e só a que a condição cita")]
    public async Task Respostas_SoDeQuemFicaIndeterminado()
    {
        Guid versao = Publicar();
        Guid naAmpla = _cenario.Enviar(versao, "PRETA");
        Guid naCota = _cenario.Enviar(versao, "PRETA");

        await _cenario.CalcularAsync(versao, (naAmpla, 1, "AC"), (naCota, 1, "LB_PPI"));

        await _cenario.Respostas.ReceivedWithAnyArgs(1).LerAsync(default!, default!, default);
        await _cenario.Respostas.Received(1).LerAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(new[] { naCota })),
            Arg.Is<RespostasPedidas>(pedidas => pedidas.Dados.SetEquals(new[] { CenarioDosDestinos.CorOuRaca })), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Banca que não declara modalidades, modalidade que nenhuma banca atende e inscrição que não permite saber têm o mesmo resultado")]
    public async Task SemBanca_MesmoResultadoParaTodasAsCausas()
    {
        _atende["deficiencia"] = null;
        _atende["conferencia"] = ["LB_PPI", "LI_PPI", "LB_PCD"];
        Guid versao = Publicar();
        Guid qualquer = _cenario.Enviar(versao, "BRANCA");

        IReadOnlyList<DestinoDaConvocacao> destinos = (await _cenario.CalcularAsync(versao,
            (qualquer, 1, "LB_PCD"), (qualquer, 1, "AC"), (_cenario.Enviar(versao, corOuRaca: null), 1, "LB_PPI"),
            (_cenario.Enviar(versao, "PRETA", SituacaoInscricao.Rascunho), 1, "LB_PPI"), (Guid.CreateVersion7(), 1, "LB_PPI"),
            (_cenario.Enviar(Guid.CreateVersion7(), "PRETA"), 1, "LB_PPI"))).Value!;

        destinos.Should().HaveCount(6).And.AllSatisfy(static destino => destino.Should().BeSameAs(DestinoDaConvocacao.SemBanca));
    }

    [Fact(DisplayName = "A pergunta opcional deixada em branco deixa a pessoa fora da etapa, e não sem banca")]
    public async Task PerguntaOpcionalEmBranco_ForaDaEtapa()
    {
        Guid versao = Publicar(Obrigatoriedade.Nunca);

        DestinoDaConvocacao destino = (await _cenario.CalcularAsync(versao, (_cenario.Enviar(versao, corOuRaca: null), 1, "LB_PPI"))).Value!.Single();

        destino.Definido.Should().BeTrue();
        destino.Bancas.Should().Equal(_conferencia.Id, _analise.Id);
    }

    [Fact(DisplayName = "As bancas iguais alternam pela posição e pela ordem de entrada, sempre do mesmo jeito")]
    public async Task PosicoesRepetidas_AlternamSempreIgual()
    {
        Guid versao = Publicar();
        (Guid, int, string)[] lista = [.. new[] { 2, 1, 1, 2 }.Select(posicao => (_cenario.Enviar(versao, "PARDA"), posicao, "LI_PPI"))];

        IReadOnlyList<DestinoDaConvocacao> primeira = (await _cenario.CalcularAsync(versao, lista)).Value!;
        IReadOnlyList<DestinoDaConvocacao> segunda = (await _cenario.CalcularAsync(versao, lista)).Value!;

        primeira.Select(static destino => destino.Bancas[^1]).Should().Equal(_autodeclaracaoA.Id, _autodeclaracaoA.Id, _autodeclaracaoB.Id, _autodeclaracaoB.Id);
        segunda.Select(static destino => destino.Bancas[^1]).Should().Equal(primeira.Select(static destino => destino.Bancas[^1]));
    }

    [Fact(DisplayName = "A mesma inscrição em mais de um item tem um destino por item, cada um pela modalidade dele")]
    public async Task InscricaoRepetida_UmDestinoPorItem()
    {
        Guid versao = Publicar();
        Guid inscricao = _cenario.Enviar(versao, "PRETA");

        IReadOnlyList<DestinoDaConvocacao> destinos = (await _cenario.CalcularAsync(versao,
            (inscricao, 1, "LB_PPI"), (inscricao, 1, "AC"), (inscricao, 2, "LB_PPI"), (inscricao, 3, "LI_PPI"))).Value!;

        destinos.Select(static destino => destino.Bancas.Count).Should().Equal(3, 2, 3, 3);
        destinos.Where(static destino => destino.Bancas.Count == 3).Select(static destino => destino.Bancas[^1])
            .Should().Equal(_autodeclaracaoA.Id, _autodeclaracaoB.Id, _autodeclaracaoA.Id);
    }

    [Fact(DisplayName = "A inscrição enviada em versão anterior é lida pela versão dela, com as bancas da versão da chamada")]
    public async Task InscricaoEmVersaoAnterior_BancasDaVersaoDaChamada()
    {
        Guid anterior = _cenario.Publicar(Fase(), [], new Dictionary<string, string[]?>());
        Guid daChamada = Publicar(perguntaACorOuRaca: false);

        (await _cenario.BancasDeAsync(daChamada, _cenario.Enviar(anterior, "PRETA"), "LB_PPI")).Should().Equal(_conferencia.Id, _analise.Id, _autodeclaracaoA.Id);
        (await _cenario.CalcularAsync(daChamada, (_cenario.Enviar(daChamada, "PRETA"), 1, "LB_PPI"))).Value!.Single()
            .Should().BeSameAs(DestinoDaConvocacao.SemBanca, "o formulário da versão da chamada não pergunta a cor ou raça");
    }

    [Fact(DisplayName = "A retificação só muda o destino da chamada que fixa a versão nova")]
    public async Task Retificacao_SoMudaAChamadaDaVersaoNova()
    {
        Guid anterior = Publicar();
        BancaDaEtapa outra = Banca("outra", TipoDeBanca.AnaliseDocumental);
        Guid nova = _cenario.Publicar(Fase(), [Etapa(1, Convocado("AC"), outra)], new Dictionary<string, string[]?> { ["outra"] = ["AC"] });
        Guid inscricao = _cenario.Enviar(anterior, "BRANCA");

        (await _cenario.BancasDeAsync(anterior, inscricao, "AC")).Should().Equal(_conferencia.Id, _analise.Id);
        (await _cenario.BancasDeAsync(nova, inscricao, "AC")).Should().Equal(outra.Id);
    }

    [Fact(DisplayName = "A versão de outro processo e a fase que a versão não tem são o processo não encontrado")]
    public async Task VersaoOuFaseAlheia_ProcessoNaoEncontrado()
    {
        Guid versao = Publicar();
        ConvocacaoAEncaminhar[] convocacoes = [new(_cenario.Enviar(versao), 1, "AC")];

        Result<IReadOnlyList<DestinoDaConvocacao>> versaoAlheia = await _cenario.CalcularAsync(Guid.CreateVersion7());
        Result<IReadOnlyList<DestinoDaConvocacao>> faseAlheia = await _cenario.Servico().CalcularAsync(_cenario.ProcessoId, Chave("outra_fase"), versao, convocacoes);

        versaoAlheia.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        faseAlheia.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
    }

    private Guid Publicar(Obrigatoriedade? perguntaDaCorOuRaca = null, bool perguntaACorOuRaca = true)
    {
        PredicadoDnf autodeclaracao = ExibicaoDeTeste.QuandoTodas(
            (ModalidadeDaConvocacao, Operador.AlgumDe, Ppi), (CenarioDosDestinos.CorOuRaca, Operador.AlgumDe, new[] { "PRETA", "PARDA" }));
        return _cenario.Publicar(
            Fase(BancasDeTeste.DaFase(TipoDeBanca.AnaliseDeRecursos, Chave("recursos_da_fase"))),
            [
                Etapa(1, Convocado(Todas), _conferencia), Etapa(2, null, _analise),
                Etapa(3, autodeclaracao, _autodeclaracaoA, _autodeclaracaoB, Banca("recursos", TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia)),
                Etapa(4, Convocado("LB_PCD"), _deficiencia), Etapa(5, null, Banca("importacao", TipoDeBanca.ImportacaoDasNotasDoInep, PapelDaBanca.ImportaAsNotasDoInep)),
            ], _atende, perguntaDaCorOuRaca, perguntaACorOuRaca);
    }
}
