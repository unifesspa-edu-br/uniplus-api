namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ComprovanteDeTeste;

/// <summary>Como o comprovante chama cada pessoa da família: o nome informado e, sem ele, o número. Pessoas fictícias.</summary>
public sealed class TitulosDasOcorrenciasTests
{
    private const string Familia = "FAMILIA";
    private const string Nome = "NOME_MEMBRO_FAMILIA";
    private const string Marina = "Marina Exemplo";

    [Theory(DisplayName = "O familiar sai com o nome informado, sem os espaços das pontas, e os outros mantêm o número da ordem")]
    [InlineData(false)]
    [InlineData(true)]
    public void Dos_NomeInformado_SubstituiONumero(bool identificador) =>
        Titulos(identificador, Pessoa("a", $" {Marina} "), Pessoa("b", null), Pessoa("c", "José Exemplo"), Pessoa("d", null))
            .Should().Equal(Marina, "Integrante 2", "José Exemplo", "Integrante 4");

    [Theory(DisplayName = "Sem nome informado, o familiar continua com o número")]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(7, false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData(7, true)]
    public void Dos_SemNome_MantemONumero(object? nome, bool identificador) =>
        Titulos(identificador, new OcorrenciaDeGrupoInscricao("a", Respostas((Nome, nome)))).Should().Equal("Integrante 1");

    [Theory(DisplayName = "Familiares de mesmo nome, sem distinguir maiúsculas, saem com o nome e o número de cada um")]
    [InlineData(false)]
    [InlineData(true)]
    public void Dos_NomesIguais_AcrescentaONumero(bool identificador) =>
        Titulos(identificador, Pessoa("a", Marina), Candidata(Marina), Pessoa("b", "José Exemplo"), Pessoa("c", "MARINA EXEMPLO "))
            .Should().Equal($"{Marina} (Integrante 1)", "Você (candidato)", "José Exemplo", "MARINA EXEMPLO (Integrante 3)");

    [Fact(DisplayName = "O familiar com o nome da pessoa candidata sai só com o nome, porque ela é chamada de outro modo")]
    public void Dos_NomeDaCandidata_NaoRepete() =>
        Titulos(identificador: false, Candidata(Marina), Pessoa("a", Marina)).Should().Equal("Você (candidato)", Marina);

    [Theory(DisplayName = "O nome identificador só vira título para o dono, esteja na área cifrada ou em claro")]
    [InlineData(VisaoDoComprovante.Titular, true, Marina)]
    [InlineData(VisaoDoComprovante.Titular, false, Marina)]
    [InlineData(VisaoDoComprovante.Unidade, true, "Integrante 1")]
    [InlineData(VisaoDoComprovante.Unidade, false, "Integrante 1")]
    public void Dos_NomeIdentificador_SoParaODono(VisaoDoComprovante visao, bool cifrado, string titulo) =>
        Titulos(visao, Grupo(Nome, ClassificacaoDeProtecao.Identificador), cifrado, Pessoa("a", Marina)).Should().Equal(titulo);

    [Fact(DisplayName = "O nome que não é identificador vira título também para a unidade")]
    public void Dos_NomePessoal_TambemParaAUnidade() =>
        Titulos(VisaoDoComprovante.Unidade, Grupo(Nome), cifrado: false, Pessoa("a", Marina)).Should().Equal(Marina);

    [Fact(DisplayName = "O nome que o formulário da versão não pergunta não vira título, nem o de outro campo com o mesmo rótulo")]
    public void Dos_CampoForaDoGrupo_MantemONumero() =>
        Titulos(VisaoDoComprovante.Titular, Grupo("NOME_DO_DEPENDENTE"), cifrado: false,
            new OcorrenciaDeGrupoInscricao("a", Respostas((Nome, Marina), ("NOME_DO_DEPENDENTE", Marina))))
            .Should().Equal("Integrante 1");

    [Fact(DisplayName = "A lista das pessoas usada no cadastro da banca continua com o número, mesmo com o nome informado")]
    public void Do_NomeInformado_MantemONumero() =>
        TitulosDasOcorrencias.Do(incluiCandidato: true, [Candidata(Marina), Pessoa("a", Marina)], "Candidata").Select(static p => p.Titulo)
            .Should().Equal("Candidata", "Integrante 1");

    [Fact(DisplayName = "A impressão da ficha e do documento não traz o nome do familiar")]
    public void ToString_NaoTrazONome()
    {
        new OcorrenciaDoComprovanteDto("a", Marina, []).ToString().Should().Be(nameof(OcorrenciaDoComprovanteDto));
        new DocumentoDoComprovanteDto("RG", Marina, true, "Atendido", null, []).ToString().Should().Be(nameof(DocumentoDoComprovanteDto));
    }

    // O comprovante guarda na área cifrada o nome identificador, e nas respostas em claro o que não é.
    private static IEnumerable<string> Titulos(bool identificador, params OcorrenciaDeGrupoInscricao[] pessoas) => Titulos(VisaoDoComprovante.Titular,
        Grupo(Nome, identificador ? ClassificacaoDeProtecao.Identificador : ClassificacaoDeProtecao.Pessoal), identificador, pessoas);

    private static IEnumerable<string> Titulos(
        VisaoDoComprovante visao, GrupoDoProcesso grupo, bool cifrado, params OcorrenciaDeGrupoInscricao[] pessoas)
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteLido lido = new(inscricao, cifrado ? ComNomesCifrados(inscricao, pessoas) : Emitido(inscricao, pessoas), Envelope(), visao);
        Dictionary<(string Grupo, string OcorrenciaId), string> titulos = TitulosDasOcorrencias.Dos([grupo], lido);
        return pessoas.Select(pessoa => titulos[(Familia, pessoa.Id)]);
    }

    private static ComprovanteInscricao ComNomesCifrados(Inscricao inscricao, OcorrenciaDeGrupoInscricao[] pessoas) => Emitido(
        inscricao,
        [.. pessoas.Select(static p => p with { Respostas = p.Respostas.Where(static r => r.Key != Nome).ToDictionary() })],
        pessoas.Where(static p => p.Respostas.ContainsKey(Nome))
            .ToDictionary(static p => new CodigoDoDadoNaOcorrencia(Familia, p.Id, Nome).Codigo, static p => p.Respostas[Nome]));

    private static ComprovanteInscricao Emitido(
        Inscricao inscricao, IReadOnlyList<OcorrenciaDeGrupoInscricao> pessoas, Dictionary<string, JsonElement>? cifradas = null) => Emitir(
            inscricao, Respostas(), grupos: new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { [Familia] = pessoas }, sensiveis: cifradas);

    private static OcorrenciaDeGrupoInscricao Pessoa(string id, string? nome) => new(id, nome is null ? Respostas() : Respostas((Nome, nome)));

    private static OcorrenciaDeGrupoInscricao Candidata(string nome) =>
        new("eu", Respostas((CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato), (Nome, nome)));

    private static GrupoDoProcesso Grupo(string campo, ClassificacaoDeProtecao classificacao = ClassificacaoDeProtecao.Pessoal)
    {
        DadoDoProcesso nome = new(campo, "Nome", "Nome do membro da família.", FormaDoValorDoItem.Texto, null, classificacao,
            null, null, 0, new Dictionary<string, string>(), EhCpf: false);
        return new(Familia, "Família", null, 0, new Dictionary<string, DadoDoProcesso> { [campo] = nome }, IncluiCandidato: true);
    }
}
