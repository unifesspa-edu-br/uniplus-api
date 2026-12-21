namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConflitoDoRetornoDoInepMontadorCandidatoTests
{
    [Fact]
    public void Montar_ComIdentificadores_ExpõeNomeECpfMascarado()
    {
        ConflitoDoRetornoDoInep conflito = Conflito();
        ConflitoDoRetornoDoInepDto resultado = Montar([conflito], Dados(conflito, "Pessoa Inventada"), true)[0];
        resultado.Candidato.Nome.Should().Be("Pessoa Inventada");
        resultado.Candidato.CpfMascarado.Should().Be("***.123.456-**");
    }

    [Fact]
    public void Montar_SemIdentificadores_OmiteDadosPessoaisNoJson()
    {
        ConflitoDoRetornoDoInep conflito = Conflito();
        string json = JsonSerializer.Serialize(Montar([conflito], Dados(conflito, "Pessoa Inventada"), false)[0], JsonSerializerOptions.Web);
        json.Should().NotContain("\"nome\"").And.NotContain("\"cpfMascarado\"");
        json.Should().Contain("\"inscricaoId\"").And.Contain("\"numeroDeInscricao\"");
    }

    [Fact]
    public void Montar_SemNomeRespondido_OmiteNomeEMantemCpfNoJson()
    {
        ConflitoDoRetornoDoInep conflito = Conflito();
        string json = JsonSerializer.Serialize(Montar([conflito], Dados(conflito, null), true)[0], JsonSerializerOptions.Web);
        json.Should().NotContain("\"nome\"").And.Contain("\"cpfMascarado\"");
    }

    [Fact]
    public void Montar_ConflitoDoLote_InformaLoteDeOrigem()
    {
        ConflitoDoRetornoDoInep conflito = Conflito();
        Montar([conflito], DadosDosCandidatosDoConflito.Vazio, false)[0].LoteId.Should().Be(conflito.LoteId);
    }

    [Fact]
    public void Montar_InscricoesDiferentes_AssociaCadaCandidatoASeusDados()
    {
        ConflitoDoRetornoDoInep primeiro = Conflito(), segundo = Conflito();
        Dictionary<Guid, IdentificacaoDoInscrito> inscritos = new()
        {
            [primeiro.Inscricao.Id] = new("Pessoa Inventada", "***.123.456-**"),
            [segundo.Inscricao.Id] = new("Outra Pessoa Inventada", "***.987.654-**"),
        };
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultados = Montar([primeiro, segundo], new(inscritos, new Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), true);
        resultados.Single(c => c.Candidato.InscricaoId == primeiro.Inscricao.Id).Candidato.CpfMascarado.Should().Be("***.123.456-**");
        resultados.Single(c => c.Candidato.InscricaoId == primeiro.Inscricao.Id).Candidato.Nome.Should().Be("Pessoa Inventada");
        resultados.Single(c => c.Candidato.InscricaoId == segundo.Inscricao.Id).Candidato.CpfMascarado.Should().Be("***.987.654-**");
        resultados.Single(c => c.Candidato.InscricaoId == segundo.Inscricao.Id).Candidato.Nome.Should().Be("Outra Pessoa Inventada");
    }

    [Fact]
    public void Montar_DuasOfertas_ConservaIdentificadoresNomesEOrdens()
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito() with { CursosAtuais = [primeira, segunda] };
        Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = new()
        {
            [conflito.Inscricao.Id] = [new(primeira, "Curso Inventado", 1), new(segunda, "Outro Curso Inventado", 2)],
        };
        ConflitoDoRetornoDoInepDto resultado = Montar([conflito], new(new Dictionary<Guid, IdentificacaoDoInscrito>(), ofertas, new Dictionary<Guid, string>()), false)[0];
        resultado.Cursos.Single(c => c.Oferta.Id == primeira).Oferta.Should().Be(new OfertaEscolhidaDto(primeira, "Curso Inventado", 1));
        resultado.Cursos.Single(c => c.Oferta.Id == segunda).Oferta.Should().Be(new OfertaEscolhidaDto(segunda, "Outro Curso Inventado", 2));
    }

    [Fact]
    public void Montar_OfertaSemNome_ConservaOrdem()
    {
        Guid oferta = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = Conflito() with { CursosAtuais = [oferta] };
        Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = new() { [conflito.Inscricao.Id] = [new(oferta, null, 1)] };
        ConflitoDoRetornoDoInepDto resultado = Montar([conflito], new(new Dictionary<Guid, IdentificacaoDoInscrito>(), ofertas, new Dictionary<Guid, string>()), false)[0];
        resultado.Cursos.Single().Oferta.Should().Be(new OfertaEscolhidaDto(oferta, null, 1));
    }

    private static ConflitoDoRetornoDoInep Conflito() =>
        new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), "123", Guid.NewGuid(), null, null), true, [], [], []);

    private static DadosDosCandidatosDoConflito Dados(ConflitoDoRetornoDoInep conflito, string? nome) =>
        new(new Dictionary<Guid, IdentificacaoDoInscrito> { [conflito.Inscricao.Id] = new(nome, "***.123.456-**") },
            new Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>>(), new Dictionary<Guid, string>());

    private static IReadOnlyList<ConflitoDoRetornoDoInepDto> Montar(
        IReadOnlyList<ConflitoDoRetornoDoInep> conflitos, DadosDosCandidatosDoConflito dados, bool permitido)
    {
        (_, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(Guid.NewGuid());
        return ConflitoDoRetornoDoInepMontador.Montar(conflitos, configuracao, permitido, Guid.Empty, 2024, dados, false);
    }
}
