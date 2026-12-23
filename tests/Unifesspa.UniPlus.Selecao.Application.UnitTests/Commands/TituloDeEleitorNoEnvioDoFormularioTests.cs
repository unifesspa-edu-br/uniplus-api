namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Globalization;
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

/// <summary>De onde sai a idade que decide pedir o título de eleitor no envio da habilitação do PSR. Pessoas fictícias.</summary>
public sealed class TituloDeEleitorNoEnvioDoFormularioTests
{
    private const string NascimentoDaCandidata = "2008-01-20";

    private readonly VersaoComTituloDeEleitor _versao = new();
    private readonly CenarioDoEnvioDoFormulario _cenario;

    public TituloDeEleitorNoEnvioDoFormularioTests()
    {
        _cenario = new CenarioDoEnvioDoFormulario(_versao.Lida);
        InscreverNoDia(new DateOnly(2026, 1, 13));
        Informar();
    }

    [Theory(DisplayName = "A idade gravada na inscrição decide o título da candidata, ainda que ela já tenha 18 anos ao enviar a habilitação")]
    [InlineData("2026-01-13", false)]
    [InlineData("2026-01-25", true)]
    public async Task Enviar_TituloDaCandidata_DecidePelaIdadeDaInscricao(string diaDaInscricao, bool exige)
    {
        InscreverNoDia(DateOnly.ParseExact(diaDaInscricao, "yyyy-MM-dd", CultureInfo.InvariantCulture));

        Result<EnvioRegistrado> enviado = await _cenario.EnviarAsync();

        Recusas(enviado).Should().Equal(exige ? [Falta($"documentos.{_versao.DaCandidata.Id}")] : []);
    }

    [Fact(DisplayName = "A maioridade de cada membro da família, contada no dia do edital, decide o título dele")]
    public async Task Enviar_TituloDoMembro_DecidePelaMaioridadeDele()
    {
        Informar(("irma", "2009-01-29"), ("irmao", "2009-01-30"));

        Result<EnvioRegistrado> enviado = await _cenario.EnviarAsync();

        Recusas(enviado).Should().Equal(Falta($"documentos.{_versao.DoMembro.Id}.irma"));
    }

    [Fact(DisplayName = "Com a família só de menores, o envio é aceito, e a maioridade de cada um fica gravada com o dia dela")]
    public async Task Enviar_FamiliaSoDeMenores_GravaAMaioridade()
    {
        Informar(("irmao", "2009-01-30"));

        Result<EnvioRegistrado> enviado = await _cenario.EnviarAsync();

        Recusas(enviado).Should().BeEmpty();
        await _cenario.Convocacao.Preenchimentos.Received(1).GravarEnvioAsync(
            Arg.Is<PreenchimentoDaConvocacao>(static p => MenorNoDiaDoEdital(p.Conteudo.Preenchimento.Grupos[Familia][1])), Arg.Any<CancellationToken>());
    }

    private static bool MenorNoDiaDoEdital(OcorrenciaDeGrupoInscricao pessoa) =>
        pessoa.Calculadas[IdadeDoMembro.Maioridade] is { Resposta.ValueKind: JsonValueKind.False } maioridade && maioridade.Referencia == DiaDaMaioridade;

    // A inscrição guarda a idade que a candidata tinha no dia em que a enviou.
    private void InscreverNoDia(DateOnly dia)
    {
        int idade = IdadeDoMembro.AnosCompletos(DateOnly.ParseExact(NascimentoDaCandidata, "yyyy-MM-dd", CultureInfo.InvariantCulture), dia);
        _cenario.Convocacao.EnviadoNaInscricao = CenarioDoRascunhoDaConvocacao.Gravado(
            Respostas((Nacionalidade, "BRASILEIRO_NATO"), (Nascimento, NascimentoDaCandidata)),
            calculados: new(StringComparer.Ordinal) { [Idade] = JsonSerializer.SerializeToElement(idade) },
            datas: new(StringComparer.Ordinal) { [Idade] = dia });
    }

    private void Informar(params (string Id, string Nascimento)[] irmaos) =>
        _cenario.Convocacao.Recebido = new(Grupos: new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
        {
            [Familia] =
            [
                new("candidata", Respostas((CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato))),
                .. irmaos.Select(static i => new OcorrenciaDeGrupoInscricaoInput(
                    i.Id, Respostas((CandidatoComoMembro.DadoParentesco, "IRMAO"), (IdadeDoMembro.Nascimento, i.Nascimento)))),
            ],
        });

    private static Dictionary<string, JsonElement> Respostas(params (string Dado, string Valor)[] respostas) =>
        respostas.ToDictionary(static r => r.Dado, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal);

    private static (string? Campo, string Codigo) Falta(string campo) => (campo, InscricaoErrorCodes.DocumentoObrigatorioAusente);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result<EnvioRegistrado> enviado) =>
        enviado.Errors.Select(static e => (e.Field, e.Error.Code));
}
