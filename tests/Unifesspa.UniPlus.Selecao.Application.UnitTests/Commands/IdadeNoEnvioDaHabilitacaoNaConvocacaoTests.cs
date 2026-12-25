namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static VersaoComTituloDeEleitor;

/// <summary>
/// O título de eleitor de quem faz 18 anos perto da habilitação, na abertura, na consulta da tela, no rascunho e no envio. A inscrição foi
/// enviada aos 17 anos. Pessoas fictícias.
/// </summary>
public sealed class IdadeNoEnvioDaHabilitacaoNaConvocacaoTests
{
    private const string Pendente = "PENDENTE";
    private const string FezAnosOntem = "2008-02-03";
    private const string FazAnosAmanha = "2008-02-05";

    // 23h30 de 04/02 em Belém, quando em UTC já é dia 05.
    private static readonly DateTimeOffset FimDoDia = new(2026, 2, 5, 2, 30, 0, TimeSpan.Zero);

    private readonly VersaoComTituloDeEleitor _versao = new(IdadeNoEnvioDaHabilitacao.Dado);
    private readonly CenarioDoEnvioDoFormulario _cenario;

    public IdadeNoEnvioDaHabilitacaoNaConvocacaoTests()
    {
        _cenario = new CenarioDoEnvioDoFormulario(_versao.Lida);
        _cenario.Convocacao.Agora = FimDoDia;
        InformarSoACandidata();
    }

    [Fact(DisplayName = "Quem fez 18 anos depois da inscrição deve o título na abertura, na consulta e no envio")]
    public async Task FezDezoitoDepoisDaInscricao_DeveOTitulo()
    {
        Nascer(FezAnosOntem);

        (await SituacoesAsync()).Should().Equal(Pendente, Pendente);
        (await _cenario.Convocacao.SalvarAsync()).IsSuccess.Should().BeTrue();
        (await RecusasAsync()).Should().Equal($"documentos.{_versao.DaCandidata.Id}");
    }

    [Fact(DisplayName = "Quem só faz 18 anos amanhã, no dia de Belém, não deve o título, e o envio é aceito")]
    public async Task FazDezoitoAmanha_NaoDeve()
    {
        Nascer(FazAnosAmanha);

        (await SituacoesAsync()).Should().Equal(null, null);
        (await RecusasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Se o aniversário chega entre a abertura e o envio, o envio pede o título")]
    public async Task AniversarioEntreAAberturaEOEnvio_EnvioPede()
    {
        Nascer(FazAnosAmanha);
        (await SituacoesAsync()).Should().Equal(null, null);

        _cenario.Convocacao.Agora = FimDoDia.AddHours(1);

        (await RecusasAsync()).Should().Equal($"documentos.{_versao.DaCandidata.Id}");
        (await SituacoesAsync()).Should().Equal(Pendente, Pendente);
    }

    [Fact(DisplayName = "Depois do primeiro envio, o aniversário não muda o que se deve: nem na abertura, nem na consulta, nem no novo envio")]
    public async Task AniversarioDepoisDoPrimeiroEnvio_ContinuaAIdadeDele()
    {
        Nascer(FazAnosAmanha);
        (_cenario.Convocacao.EnviadoNesta, _cenario.Convocacao.EnviadoEm) = (true, FimDoDia);

        _cenario.Convocacao.Agora = FimDoDia.AddDays(3);

        (await SituacoesAsync()).Should().Equal(null, null);
        (await RecusasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O envio feito em outra convocação não conta: nesta, a idade é a do dia")]
    public async Task EnviadoEmOutraConvocacao_NaoConta()
    {
        Nascer(FazAnosAmanha);
        (_cenario.Convocacao.JaEnviado, _cenario.Convocacao.EnviadoEm) = (true, FimDoDia);

        _cenario.Convocacao.Agora = FimDoDia.AddDays(3);

        (await SituacaoNaTelaAsync()).Should().Be(Pendente);
    }

    [Fact(DisplayName = "Com a data de nascimento corrigida, a idade é calculada de novo no mesmo dia do primeiro envio")]
    public async Task NascimentoCorrigido_MesmoDia()
    {
        (_cenario.Convocacao.EnviadoNesta, _cenario.Convocacao.EnviadoEm) = (true, FimDoDia);
        _cenario.Convocacao.Agora = FimDoDia.AddDays(3);
        Nascer(FezAnosOntem);
        (await SituacoesAsync()).Should().Equal(Pendente, Pendente);

        Nascer(FazAnosAmanha);

        (await SituacoesAsync()).Should().Equal([null, null], "no dia do primeiro envio a pessoa ainda tinha 17 anos");
    }

    private async Task<string?[]> SituacoesAsync() => [Situacao((await _cenario.Convocacao.AbrirAsync()).Value!.Documentos), await SituacaoNaTelaAsync()];

    private async Task<string?> SituacaoNaTelaAsync() => Situacao((await _cenario.Convocacao.AvaliarNaTelaAsync()).Value!);

    private string? Situacao(DocumentosDaInscricaoDto documentos) => documentos.Fases.SelectMany(static fase => fase.Documentos)
        .SingleOrDefault(d => d.ExigenciaId == _versao.DaCandidata.Id)?.Situacao.Codigo;

    private async Task<string?[]> RecusasAsync()
    {
        (string? Campo, string Codigo)[] recusas = [.. (await _cenario.EnviarAsync()).Errors.Select(static e => (e.Field, e.Error.Code))];
        recusas.Should().OnlyContain(static recusa => recusa.Codigo == InscricaoErrorCodes.DocumentoObrigatorioAusente);
        return [.. recusas.Select(static recusa => recusa.Campo)];
    }

    // A inscrição guarda a idade do dia em que foi enviada, que não é a que decide aqui.
    private void Nascer(string dia) => _cenario.Convocacao.EnviadoNaInscricao = CenarioDoRascunhoDaConvocacao.Gravado(
        Respostas((Nacionalidade, "BRASILEIRO_NATO"), (Nascimento, dia)),
        calculados: new(StringComparer.Ordinal) { [Idade] = JsonSerializer.SerializeToElement(17) },
        datas: new(StringComparer.Ordinal) { [Idade] = new DateOnly(2026, 1, 13) });

    private void InformarSoACandidata()
    {
        Dictionary<string, JsonElement> candidata = Respostas((CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato));
        _cenario.Convocacao.Recebido = new(Grupos: new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
        {
            [Familia] = [new("candidata", candidata)],
        });
        _cenario.Convocacao.Preenchimentos.ObterConteudoAsync(
                Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(),
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal) { [Familia] = [new("candidata", candidata)] }, []));
    }

    private static Dictionary<string, JsonElement> Respostas(params (string Dado, string Valor)[] respostas) =>
        respostas.ToDictionary(static r => r.Dado, static r => JsonSerializer.SerializeToElement(r.Valor), StringComparer.Ordinal);
}
