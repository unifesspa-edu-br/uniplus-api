namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>Se a pessoa tinha respondido sim a um dado no instante em que o resultado foi calculado.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RespostasSimNoInstanteTests(InscricaoDbFixture fixture)
{
    // Um dado próprio: os do formulário de teste trazem regra atrelada, como o nome social, obrigatório a quem o deseja.
    private const string Dado = "SOLICITA_FADA";

    private static readonly DateTimeOffset Calculo = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

    private static readonly DefinicaoDaResposta SimOuNao =
        new(TipoDoValorDeResposta.SimOuNao, Multivalorado: false, Identificador: false);

    private static readonly RespostasAdmitidas ComODado = Admitidas with
    {
        Definicoes = new Dictionary<string, DefinicaoDaResposta>(Admitidas.Definicoes) { [Dado] = SimOuNao },
        DoNivelSuperior = new HashSet<string>(Admitidas.DoNivelSuperior) { Dado },
        Formularios = FormulariosDoProcessoDeTeste.Produtores(
            [.. DefinicoesDasRespostas.Keys, .. DefinicoesDosDerivados.Keys, "MODALIDADE", "MODALIDADE_SEGUNDA_OPCAO", Dado],
            ["COMPOSICAO_FAMILIAR"]),
    };

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Theory(DisplayName = "Vale a resposta do último comprovante até o cálculo; a do posterior é ignorada")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Obter_ComprovantePosterior_Ignorado(bool noCalculo, bool depois)
    {
        Inscricao inscricao = await GravarAsync(
            Envio(Calculo.AddDays(-2), depois), Envio(Calculo, noCalculo), Envio(Calculo.AddMinutes(1), depois));

        (await LerAsync(inscricao))[inscricao.Id].Should().Be(noCalculo);
    }

    [Fact(DisplayName = "A resposta derivada pelo sistema vale como a informada")]
    public async Task Obter_DadoDerivado_Sim()
    {
        Inscricao inscricao = await GravarAsync(new ConteudoDoEnvio
        {
            Instante = Calculo,
            Admitidas = ComODado,
            Derivados = Respostas((Dado, true)),
            DefinicoesDosDerivados = new(DefinicoesDosDerivados) { [Dado] = SimOuNao },
        });

        (await LerAsync(inscricao))[inscricao.Id].Should().BeTrue();
    }

    [Fact(DisplayName = "Quem não respondeu não disse sim, e quem só enviou depois do cálculo não aparece")]
    public async Task Obter_SemRespostaOuSemEnvio()
    {
        Inscricao semResposta = await GravarAsync(new ConteudoDoEnvio { Instante = Calculo });
        Inscricao enviadaDepois = await GravarAsync(Envio(Calculo.AddMinutes(1), true));

        (await LerAsync(semResposta))[semResposta.Id].Should().BeFalse();
        (await LerAsync(enviadaDepois)).Should().BeEmpty();
    }

    private async Task<Inscricao> GravarAsync(params ConteudoDoEnvio[] envios)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ComprovanteInscricao[] comprovantes = [.. envios.Select(envio => Enviar(inscricao, "000906", envio).Value!)];
        await _cenario.GravarAsync(inscricao, comprovantes);
        return inscricao;
    }

    private async Task<IReadOnlyDictionary<Guid, bool>> LerAsync(Inscricao inscricao)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await _cenario.Comprovantes(contexto).ObterRespostasSimNoInstanteAsync([inscricao.Id], Dado, Calculo);
    }

    private static ConteudoDoEnvio Envio(DateTimeOffset instante, bool resposta) =>
        new() { Instante = instante, Admitidas = ComODado, Respostas = Respostas((Dado, resposta)) };
}
