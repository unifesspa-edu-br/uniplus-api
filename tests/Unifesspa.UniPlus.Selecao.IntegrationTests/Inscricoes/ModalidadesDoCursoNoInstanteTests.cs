namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>As modalidades em que a pessoa concorria num curso, no instante em que o resultado foi calculado.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ModalidadesDoCursoNoInstanteTests(InscricaoDbFixture fixture)
{
    private static readonly DateTimeOffset Calculo = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid SegundaOferta = Guid.CreateVersion7();

    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "Vale o último comprovante até o cálculo, inclusive o do próprio instante; o posterior é ignorado")]
    public async Task Obter_ComprovantePosterior_Ignorado()
    {
        Inscricao inscricao = await GravarAsync(
            Envio(Calculo.AddDays(-2), "ANTIGA"), Envio(Calculo, "VIGENTE"), Envio(Calculo.AddMinutes(1), "POSTERIOR"));

        (await LerAsync(inscricao, OfertaDoProcesso))[inscricao.Id].Should().Equal("VIGENTE");
    }

    [Fact(DisplayName = "As modalidades são as da opção em que a pessoa escolheu o curso, a primeira ou a segunda")]
    public async Task Obter_SegundaOpcao_ModalidadesDela()
    {
        Inscricao inscricao = await GravarAsync(EnvioComDuasOpcoes());

        (await LerAsync(inscricao, OfertaDoProcesso))[inscricao.Id].Should().Equal("DA_PRIMEIRA");
        (await LerAsync(inscricao, SegundaOferta))[inscricao.Id].Should().Equal("DA_SEGUNDA");
    }

    [Fact(DisplayName = "Quem não escolheu o curso, ou só enviou depois do cálculo, não aparece")]
    public async Task Obter_SemOCursoOuSemEnvio_NaoAparece()
    {
        Inscricao semOCurso = await GravarAsync(Envio(Calculo, "AC"));
        Inscricao enviadaDepois = await GravarAsync(Envio(Calculo.AddMinutes(1), "AC"));

        (await LerAsync(semOCurso, Guid.CreateVersion7())).Should().BeEmpty();
        (await LerAsync(enviadaDepois, OfertaDoProcesso)).Should().BeEmpty();
    }

    private async Task<Inscricao> GravarAsync(params ConteudoDoEnvio[] envios)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ComprovanteInscricao[] comprovantes = [.. envios.Select(envio => Enviar(inscricao, "000905", envio).Value!)];
        await _cenario.GravarAsync(inscricao, comprovantes);
        return inscricao;
    }

    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> LerAsync(Inscricao inscricao, Guid ofertaCursoId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await _cenario.Comprovantes(contexto).ObterModalidadesDoCursoNoInstanteAsync([inscricao.Id], ofertaCursoId, Calculo);
    }

    private static ConteudoDoEnvio Envio(DateTimeOffset instante, string modalidade) => new()
    {
        Instante = instante,
        Avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with { Modalidades = Concorrendo(modalidade) },
    };

    private static ConteudoDoEnvio EnvioComDuasOpcoes() => new()
    {
        Instante = Calculo,
        Admitidas = Admitidas with { OfertasDeCurso = new HashSet<Guid> { OfertaDoProcesso, SegundaOferta }, OpcoesDeCurso = new(2, false) },
        SegundaOfertaDeCurso = SegundaOferta,
        Avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Modalidades = Concorrendo("DA_PRIMEIRA"),
            ModalidadesSegundaOpcao = Concorrendo("DA_SEGUNDA"),
        },
    };

    private static ModalidadesDeConcorrencia Concorrendo(string codigo) =>
        new(SituacaoDasModalidades.Concorre, [new ModalidadeDeConcorrencia(codigo, codigo, 0)], [], new DependenciasDaAvaliacao([], []));
}
