namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>As modalidades em que a pessoa concorria num curso, no instante em que o resultado foi calculado.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ModalidadesDoCursoNoInstanteTests(InscricaoDbFixture fixture)
{
    private const string Numero = "000905";

    private static readonly DateTimeOffset Calculo = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid SegundaOferta = Guid.CreateVersion7();

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "Vale o último comprovante até o cálculo, inclusive o do próprio instante; o posterior é ignorado")]
    public async Task Obter_ComprovantePosterior_Ignorado()
    {
        Inscricao inscricao = await _cenario.GravarEnviadaAsync(
            Numero, Envio(Calculo.AddDays(-2), "ANTIGA"), Envio(Calculo, "VIGENTE"), Envio(Calculo.AddMinutes(1), "POSTERIOR"));

        (await LerAsync(inscricao, OfertaDoProcesso))[inscricao.Id].Should().Equal("VIGENTE");
    }

    [Fact(DisplayName = "As modalidades são as da opção em que a pessoa escolheu o curso, a primeira ou a segunda")]
    public async Task Obter_SegundaOpcao_ModalidadesDela()
    {
        Inscricao inscricao = await _cenario.GravarEnviadaAsync(Numero, EnvioComDuasOpcoes(
            SegundaOferta, [Modalidade("DA_PRIMEIRA")], [Modalidade("DA_SEGUNDA")]) with
        { Instante = Calculo });

        (await LerAsync(inscricao, OfertaDoProcesso))[inscricao.Id].Should().Equal("DA_PRIMEIRA");
        (await LerAsync(inscricao, SegundaOferta))[inscricao.Id].Should().Equal("DA_SEGUNDA");
    }

    [Fact(DisplayName = "Quem não escolheu o curso, ou só enviou depois do cálculo, não aparece")]
    public async Task Obter_SemOCursoOuSemEnvio_NaoAparece()
    {
        Inscricao semOCurso = await _cenario.GravarEnviadaAsync(Numero, Envio(Calculo, "AC"));
        Inscricao enviadaDepois = await _cenario.GravarEnviadaAsync(Numero, Envio(Calculo.AddMinutes(1), "AC"));

        (await LerAsync(semOCurso, Guid.CreateVersion7())).Should().BeEmpty();
        (await LerAsync(enviadaDepois, OfertaDoProcesso)).Should().BeEmpty();
    }

    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> LerAsync(Inscricao inscricao, Guid ofertaCursoId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await _cenario.Comprovantes(contexto).ObterModalidadesDoCursoNoInstanteAsync([inscricao.Id], ofertaCursoId, Calculo);
    }

    private static ConteudoDoEnvio Envio(DateTimeOffset instante, string modalidade) => new()
    {
        Instante = instante,
        Avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with { Modalidades = Concorrendo(Modalidade(modalidade)) },
    };

    private static ModalidadeDeConcorrencia Modalidade(string codigo) => new(codigo, codigo, 0);
}
