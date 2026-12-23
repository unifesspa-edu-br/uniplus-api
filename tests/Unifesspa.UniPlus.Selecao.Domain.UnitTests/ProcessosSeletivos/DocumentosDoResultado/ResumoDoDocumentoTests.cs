namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ResumoDoDocumentoTests
{
    private static readonly Guid Fernanda = Identidade(102);
    private static readonly Guid Helena = Identidade(104);
    private static readonly Guid PrimeiroParecer = Identidade(501);
    private static readonly Guid SegundoParecer = Identidade(502);

    private static readonly NomeGravado[] Nomes =
    [
        new(Fernanda, "NOME", "\"Fernanda Laura Nicole Drumond\"", Cifrado: false),
        new(Fernanda, "NOME_SOCIAL", "\"Ariel Drumond\"", Cifrado: false),
        new(Fernanda, "PREFERE_NOME_SOCIAL", "false", Cifrado: false),
        new(Helena, "NOME", "\"Helena Bianca Sueli Rezende\"", Cifrado: false),
    ];

    private static readonly CalculoDaClassificacao Calculo = ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Concluida());

    private static string Base => Resumo();

    [Fact(DisplayName = "Os mesmos dados, em outra ordem e de outro cálculo igual, têm o mesmo resumo")]
    public void De_MesmosDadosEmOutraOrdem_MesmoResumo()
    {
        CalculoDaClassificacao outro = ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Concluida(), numero: 2);

        string resumo = ResumoDoDocumento.De(outro, [SegundoParecer, PrimeiroParecer], new NomeCompleto(), [.. Nomes.Reverse()]);

        resumo.Should().Be(Base).And.MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact(DisplayName = "Outro resultado do cálculo muda o resumo")]
    public void De_OutroResultado_MudaOResumo()
    {
        ClassificacaoConcluida concluida = ApoioDoCalculoDaClassificacao.Concluida();
        CalculoDaClassificacao outro = ApoioDoCalculoDaClassificacao.Registrar(concluida with
        {
            ListasDeEspera = [.. concluida.ListasDeEspera.Select(static lista => lista with { Modalidades = [] })],
        });

        ResumoDoDocumento.De(outro, [PrimeiroParecer, SegundoParecer], new NomeCompleto(), Nomes).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Outra versão da configuração muda o resumo, mesmo com o mesmo resultado")]
    public void De_OutraVersaoDaConfiguracao_MudaOResumo()
    {
        CalculoDaClassificacao outro = CalculoDaClassificacao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(ApoioDoCalculoDaClassificacao.Processo, "resultado-preliminar", 2), 1,
            new(Identidade(9999), ApoioDoCalculoDaClassificacao.Etapa, ApoioDoCalculoDaClassificacao.ResumoDasEntradas),
            ApoioDoCalculoDaClassificacao.Concluida(), new("conta-do-ceps", null, ApoioDoCalculoDaClassificacao.Instante));

        outro.ResumoDoResultado.Should().Be(Calculo.ResumoDoResultado);
        ResumoDoDocumento.De(outro, [PrimeiroParecer, SegundoParecer], new NomeCompleto(), Nomes).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Um parecer válido diferente muda o resumo")]
    public void De_OutroParecer_MudaOResumo()
    {
        Resumo(pareceres: [PrimeiroParecer]).Should().NotBe(Base);
        Resumo(pareceres: [PrimeiroParecer, Identidade(503)]).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Cada forma de publicar o nome, e cada regra de abreviação, dá um resumo diferente")]
    public void De_OutrosCamposPublicos_MudaOResumo()
    {
        string[] resumos =
        [
            Base, Resumo(new SemNome()), Resumo(new NomeAbreviado(RegrasDeNomeAbreviado.Vigente)), Resumo(new NomeAbreviado("outra_regra")),
        ];

        resumos.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Trocar só a preferência pelo nome social muda o resumo")]
    public void De_OutraPreferenciaPeloNomeSocial_MudaOResumo() =>
        Resumo(nomes: [.. Nomes.Select(static n => n.DadoCodigo == "PREFERE_NOME_SOCIAL" ? n with { Valor = "true" } : n)]).Should().NotBe(Base);

    [Fact(DisplayName = "Mudar um nome, o dado em que ele está ou a inscrição dele muda o resumo")]
    public void De_OutroNomeGravado_MudaOResumo()
    {
        string[] resumos =
        [
            Base,
            Resumo(nomes: [Nomes[0] with { Valor = "\"Fernanda Drumond\"" }, .. Nomes[1..]]),
            Resumo(nomes: [Nomes[0] with { DadoCodigo = "NOME_DA_MAE" }, .. Nomes[1..]]),
            Resumo(nomes: [Nomes[0] with { InscricaoId = Helena }, .. Nomes[1..]]),
            Resumo(nomes: Nomes[1..]),
        ];

        resumos.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "O mesmo nome, que passa de não cifrado a cifrado, muda o resumo")]
    public void De_NomePassaACifrado_MudaOResumo()
    {
        string cifra = Convert.ToBase64String(Encoding.UTF8.GetBytes(Nomes[0].Valor));

        Resumo(nomes: [Nomes[0] with { Valor = cifra, Cifrado = true }, .. Nomes[1..]]).Should().NotBe(Base);
    }

    [Fact(DisplayName = "O texto do nome gravado mostra só a inscrição")]
    public void ToString_NomeGravado_SemOValor() => Nomes[0].ToString().Should().Be($"Inscrição {Fernanda}");

    private static string Resumo(FormaDoNomePublico? forma = null, Guid[]? pareceres = null, NomeGravado[]? nomes = null) =>
        ResumoDoDocumento.De(Calculo, pareceres ?? [PrimeiroParecer, SegundoParecer], forma ?? new NomeCompleto(), nomes ?? Nomes);
}
