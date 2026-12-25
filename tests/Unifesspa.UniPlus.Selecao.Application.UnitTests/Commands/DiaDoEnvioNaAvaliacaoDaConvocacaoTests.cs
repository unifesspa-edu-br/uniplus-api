namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static VersaoComTituloDeEleitor;

/// <summary>
/// O dia que decide o limite de data nos quatro momentos do formulário: a abertura, a consulta da tela, o rascunho e o envio. Pessoas
/// fictícias.
/// </summary>
public sealed class DiaDoEnvioNaAvaliacaoDaConvocacaoTests
{
    private const string Pendente = "PENDENTE";
    private const string PodeSerExigido = "PODE_SER_EXIGIDO";
    private const string Hoje = "2026-02-04";
    private const string Amanha = "2026-02-05";

    // 23h30 de 04/02 em Belém, quando em UTC já é dia 05.
    private static readonly DateTimeOffset FimDoDia = new(2026, 2, 5, 2, 30, 0, TimeSpan.Zero);

    private static readonly LimiteDeData NoEnvio = LimiteDeData.NoEnvio(anos: 0, dias: 0);

    private VersaoComTituloDeEleitor _versao = null!;
    private CenarioDoEnvioDoFormulario _cenario = null!;

    public DiaDoEnvioNaAvaliacaoDaConvocacaoTests() => Preparar(new FaixaDeData(minima: null, NoEnvio));

    private void Preparar(FaixaDeData nascimento)
    {
        _versao = new VersaoComTituloDeEleitor(nascimento);
        _cenario = new CenarioDoEnvioDoFormulario(_versao.Lida);
        _cenario.Convocacao.Agora = FimDoDia;
        _cenario.Convocacao.EnviadoNaInscricao = CenarioDoRascunhoDaConvocacao.Gravado(
            Respostas((Nacionalidade, "BRASILEIRO_NATO"), (Nascimento, "2008-01-20")),
            calculados: new(StringComparer.Ordinal) { [Idade] = JsonSerializer.SerializeToElement(17) },
            datas: new(StringComparer.Ordinal) { [Idade] = new DateOnly(2026, 1, 13) });
    }

    [Fact(DisplayName = "Com a família toda respondida, a abertura e a consulta mostram pendente o documento que o envio cobra")]
    public async Task FamiliaRespondida_OsMomentosConcordam()
    {
        Informar("2000-05-12");

        (await SituacaoNaTelaAsync()).Should().Be(Pendente);
        (await SituacaoNaAberturaAsync()).Should().Be(Pendente);
        (await _cenario.Convocacao.SalvarAsync()).IsSuccess.Should().BeTrue();
        Recusas(await _cenario.EnviarAsync()).Should().Equal(($"documentos.{_versao.DoMembro.Id}.irma", InscricaoErrorCodes.DocumentoObrigatorioAusente));
    }

    [Fact(DisplayName = "Quem nasceu hoje, no dia de Belém, é menor nos quatro momentos, e o envio é aceito")]
    public async Task NascimentoDeHoje_Decide()
    {
        Informar(Hoje);

        (await SituacaoNaTelaAsync()).Should().BeNull("o documento não exigido sai da lista");
        (await SituacaoNaAberturaAsync()).Should().BeNull("o documento não exigido sai da lista");
        (await _cenario.Convocacao.SalvarAsync()).IsSuccess.Should().BeTrue();
        Recusas(await _cenario.EnviarAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O nascimento de amanhã fica sem decisão na abertura e na consulta, e o rascunho e o envio o recusam")]
    public async Task NascimentoDeAmanha_Recusa()
    {
        Informar(Amanha);
        string campo = $"{Familia}.irma.{IdadeDoMembro.Nascimento}";

        (await SituacaoNaTelaAsync()).Should().Be(PodeSerExigido);
        (await SituacaoNaAberturaAsync()).Should().Be(PodeSerExigido);
        (await _cenario.Convocacao.SalvarAsync()).Errors.Select(static e => e.Field).Should().Contain(campo);
        (await _cenario.EnviarAsync()).Errors.Where(e => e.Field == campo).Select(static e => e.Error.Code)
            .Should().Equal(InscricaoErrorCodes.DataForaDaFaixa);
    }

    [Fact(DisplayName = "Se o dia vira entre a abertura e o envio, vale o dia do envio")]
    public async Task ViradaDoDia_ValeODiaDoEnvio()
    {
        Informar(Amanha);
        (await SituacaoNaAberturaAsync()).Should().Be(PodeSerExigido);

        _cenario.Convocacao.Agora = FimDoDia.AddHours(1);

        (await SituacaoNaAberturaAsync()).Should().BeNull("o documento não exigido sai da lista");
        Recusas(await _cenario.EnviarAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O formulário já enviado, com data só limitada até o envio, mostra os mesmos documentos dias depois")]
    public async Task JaEnviado_AbertoDepois_MostraOMesmo()
    {
        Informar("2000-05-12");
        _cenario.Convocacao.EnviadoNesta = true;
        string? noDia = await SituacaoNaAberturaAsync();

        _cenario.Convocacao.Agora = FimDoDia.AddDays(3);

        (await SituacaoNaAberturaAsync()).Should().Be(noDia).And.Be(Pendente);
    }

    [Fact(DisplayName = "Com data mínima contada do envio, a abertura do formulário já enviado mostra o que o reenvio daquele dia cobra")]
    public async Task JaEnviado_ComDataMinima_AberturaConcordaComOReenvio()
    {
        Preparar(new FaixaDeData(LimiteDeData.NoEnvio(anos: 0, dias: -1), NoEnvio));
        Informar("2026-02-03");
        Recusas(await _cenario.EnviarAsync()).Should().BeEmpty();
        _cenario.Convocacao.EnviadoNesta = true;

        _cenario.Convocacao.Agora = FimDoDia.AddDays(1);

        (await SituacaoNaAberturaAsync()).Should().Be(PodeSerExigido);
        (await _cenario.EnviarAsync()).Errors.Select(static e => e.Field).Should().Contain($"{Familia}.irma.{IdadeDoMembro.Nascimento}");
    }

    private async Task<string?> SituacaoNaTelaAsync() => Situacao((await _cenario.Convocacao.AvaliarNaTelaAsync()).Value!);

    private async Task<string?> SituacaoNaAberturaAsync() => Situacao((await _cenario.Convocacao.AbrirAsync()).Value!.Documentos);

    private string? Situacao(DocumentosDaInscricaoDto documentos) => documentos.Fases.SelectMany(static fase => fase.Documentos)
        .SingleOrDefault(d => d.ExigenciaId == _versao.DoMembro.Id && d.OcorrenciaId == "irma")?.Situacao.Codigo;

    // A mesma família está na tela e guardada, para a abertura ler o que a consulta e o envio recebem.
    private void Informar(string nascimento)
    {
        Dictionary<string, JsonElement> candidata = Respostas((CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato));
        Dictionary<string, JsonElement> irma = Respostas(
            (CandidatoComoMembro.DadoParentesco, "IRMAO"), (IdadeDoMembro.Nascimento, nascimento));
        _cenario.Convocacao.Recebido = new(Grupos: new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
        {
            [Familia] = [new("candidata", candidata), new("irma", irma)],
        });
        _cenario.Convocacao.Preenchimentos.ObterConteudoAsync(
                Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal)
                {
                    [Familia] = [new("candidata", candidata), new("irma", irma)],
                }, []));
    }

    private static Dictionary<string, JsonElement> Respostas(params (string Dado, string Valor)[] respostas) =>
        respostas.ToDictionary(static r => r.Dado, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result<EnvioRegistrado> enviado) =>
        enviado.Errors.Select(static e => (e.Field, e.Error.Code));
}
