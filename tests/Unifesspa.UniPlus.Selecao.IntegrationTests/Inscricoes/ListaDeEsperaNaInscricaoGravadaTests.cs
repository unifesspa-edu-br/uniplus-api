namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ListaDeEsperaNaInscricaoGravadaTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);
    private static readonly Guid Segunda = Guid.CreateVersion7();
    private static RespostasAdmitidas ComPergunta => Admitidas with
    {
        OpcoesDeCurso = new(2, true),
        OfertasDeCurso = new HashSet<Guid> { OfertaDoProcesso, Segunda },
    };

    [Fact]
    public async Task Salvar_Indicacao_PersisteAoReler()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Salvar(inscricao, Segunda).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);

        Inscricao relida = await _cenario.LerAtivaAsync(inscricao, PersonasDeTeste.FernandaDrumond);

        relida.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().Be(Segunda);
    }

    [Fact]
    public async Task Salvar_Nulo_SubstituiIndicacaoEGravaAusencia()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Salvar(inscricao, Segunda).IsSuccess.Should().BeTrue();
        Salvar(inscricao, null).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);

        Inscricao relida = await _cenario.LerAsync(inscricao.Id);

        relida.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Enviar_ComIndicacao_GravaNoComprovante(int ordem)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Guid? escolha = ordem == 1 ? OfertaDoProcesso : ordem == 2 ? Segunda : null;
        ComprovanteInscricao comprovante = EnviarComIndicacao(inscricao, escolha).Value!;
        await _cenario.GravarAsync(inscricao, comprovante);

        Inscricao relida = await _cenario.LerAsync(inscricao.Id);
        ComprovanteInscricao gravado = (await _cenario.ComprovantesGravadosAsync(inscricao.Id)).Single();
        relida.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().Be(escolha);
        gravado.OfertaCursoListaDeEsperaId.Should().Be(escolha);
        gravado.IntegridadeConfere().Should().BeTrue();
        gravado.OfertaCursoId.Should().Be(OfertaDoProcesso);
        gravado.OfertaCursoSegundaOpcaoId.Should().Be(Segunda);
    }

    [Fact]
    public async Task Corrigir_IndicacaoSubstituida_GeraNovoComprovante()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ComprovanteInscricao primeiro = EnviarComIndicacao(inscricao, OfertaDoProcesso, new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero)).Value!;
        ComprovanteInscricao ultimo = EnviarComIndicacao(inscricao, Segunda, new DateTimeOffset(2026, 10, 10, 12, 1, 0, TimeSpan.Zero)).Value!;
        await _cenario.GravarAsync(inscricao, primeiro, ultimo);

        IReadOnlyList<ComprovanteInscricao> lidos = await _cenario.ComprovantesGravadosAsync(inscricao.Id);

        lidos.Select(static c => c.OfertaCursoListaDeEsperaId).Should().Equal(OfertaDoProcesso, Segunda);
        lidos.Should().OnlyContain(c => c.IntegridadeConfere());
    }

    [Fact]
    public async Task Salvar_EditalNaoPede_RecusaSemGravarEscolha()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Result recusado = inscricao.Salvar(Preenchimento(Segunda), ComPergunta with { OpcoesDeCurso = new(2, false) }, PrecondicaoDe(inscricao));
        recusado.Errors.Should().ContainSingle(e => e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaNaoPrevista);
        await _cenario.GravarAsync(inscricao);

        (await _cenario.LerAsync(inscricao.Id)).Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
    }

    [Fact]
    public async Task Salvar_CursoForaDasOpcoes_RecusaSemGravarEscolha()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Result recusado = Salvar(inscricao, Guid.CreateVersion7());
        recusado.Errors.Should().ContainSingle(e => e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaForaDasOpcoes);
        await _cenario.GravarAsync(inscricao);

        (await _cenario.LerAsync(inscricao.Id)).Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
    }

    [Fact]
    public async Task Salvar_TodasAsRecusas_ObedeceAOrdem()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Guid fora = Guid.CreateVersion7();
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(fora, fora, fora), Respostas(), SemGrupos(), []);
        Result recusado = inscricao.Salvar(pedido, ComPergunta with { OpcoesDeCurso = new(2, false) }, PrecondicaoDe(inscricao));
        await _cenario.GravarAsync(inscricao);

        recusado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("ofertaCursoId", InscricaoErrorCodes.OfertaForaDoProcesso),
            ("ofertaCursoSegundaOpcaoId", InscricaoErrorCodes.SegundaOpcaoIgualAPrimeira),
            ("ofertaCursoSegundaOpcaoId", InscricaoErrorCodes.OfertaForaDoProcesso),
            ("ofertaCursoListaDeEsperaId", InscricaoErrorCodes.ListaDeEsperaNaoPrevista));
    }

    [Fact]
    public async Task Reenviar_InscricaoAntigaSemListaComOutroDadoAlterado_Aceita()
    {
        Inscricao antiga = await GravarInscricaoAntigaAsync();
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(
            antiga.Formulario.Preenchimento.Opcoes, Respostas(("DESEJA_NOME_SOCIAL", false)), SemGrupos(), []);
        Result<ComprovanteInscricao> resultado = Reenviar(antiga, pedido);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    [Fact]
    public async Task Reenviar_InscricaoAntigaSemListaComPrimeiraAlterada_Recusa()
    {
        Inscricao antiga = await GravarInscricaoAntigaAsync();
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(Segunda, null), Respostas(), SemGrupos(), []);
        Reenviar(antiga, pedido).Errors.Should().Contain(e =>
            e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaObrigatoria);
    }

    [Fact]
    public async Task Comprovante_InscricaoAntigaSemLista_PreservaAusenciaDaEscolha()
    {
        Inscricao antiga = await GravarInscricaoAntigaAsync();
        ComprovanteInscricao comprovante = (await _cenario.ComprovantesGravadosAsync(antiga.Id)).Single();
        comprovante.OfertaCursoListaDeEsperaId.Should().BeNull();
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    private async Task<Inscricao> GravarInscricaoAntigaAsync()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Result<ComprovanteInscricao> envio = inscricao.Submeter("000901", Preenchimento(null),
            ComPergunta with { OpcoesDeCurso = new(2, false) },
            new ApuracaoDoEnvio(FormularioDeTeste.AvaliacaoSemOcultos, Respostas(), DefinicoesDosDerivados, []), PrecondicaoDe(inscricao), DateTimeOffset.UtcNow);
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
        await _cenario.GravarAsync(inscricao, envio.Value!);
        return await _cenario.LerAsync(inscricao.Id);
    }

    private static Result<ComprovanteInscricao> Reenviar(Inscricao inscricao, PreenchimentoDoCandidato pedido) =>
        inscricao.Submeter("000902", pedido, ComPergunta,
            new ApuracaoDoEnvio(FormularioDeTeste.AvaliacaoSemOcultos, Respostas(), DefinicoesDosDerivados, []), PrecondicaoDe(inscricao), DateTimeOffset.UtcNow);

    private static Result Salvar(Inscricao inscricao, Guid? espera) =>
        inscricao.Salvar(Preenchimento(espera), ComPergunta, PrecondicaoDe(inscricao));

    private static PreenchimentoDoCandidato Preenchimento(Guid? espera) => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, espera), new Dictionary<string, JsonElement>(), SemGrupos(), []);

    private static Result<ComprovanteInscricao> EnviarComIndicacao(Inscricao inscricao, Guid? espera, DateTimeOffset? instante = null) => inscricao.Submeter(
        "000901", Preenchimento(espera), ComPergunta,
        new ApuracaoDoEnvio(FormularioDeTeste.AvaliacaoSemOcultos, Respostas(), DefinicoesDosDerivados, []), PrecondicaoDe(inscricao), instante ?? DateTimeOffset.UtcNow);
}
