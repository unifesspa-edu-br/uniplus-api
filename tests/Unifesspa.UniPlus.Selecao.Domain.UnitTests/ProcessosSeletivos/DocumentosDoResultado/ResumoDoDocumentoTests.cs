namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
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

    [Fact(DisplayName = "Outro parecer preliminar usado muda o resumo")]
    public void SemAssinantes_OutroParecerPreliminar_MudaResumo() =>
        ComOrigem(new(Identidade(100), [PrimeiroParecer])).Should().NotBe(ComOrigem(new(Identidade(100), [SegundoParecer])));

    [Fact(DisplayName = "Outra versão do preliminar muda o resumo")]
    public void SemAssinantes_OutraVersaoPreliminar_MudaResumo() =>
        ComOrigem(new(Identidade(100), [PrimeiroParecer])).Should().NotBe(ComOrigem(new(Identidade(101), [PrimeiroParecer])));

    [Fact(DisplayName = "A ordem dos pareceres preliminares não muda o resumo")]
    public void SemAssinantes_OrdemDosPareceresPreliminares_MesmoResumo() =>
        ComOrigem(new(Identidade(100), [PrimeiroParecer, SegundoParecer])).Should().Be(ComOrigem(new(Identidade(100), [SegundoParecer, PrimeiroParecer])));

    [Fact(DisplayName = "Sem origem preliminar o resumo usa origem nula")]
    public void SemAssinantes_SemOrigem_UsaOrigemNula() => ComOrigem(null).Should().Be(Base);

    private static string ComOrigem(OrigemDosMotivosDoPreliminar? origem) =>
        ResumoDoDocumento.SemAssinantes(Calculo, [PrimeiroParecer, SegundoParecer], new NomeCompleto(), Nomes, origem);

    [Fact(DisplayName = "Os mesmos dados, em outra ordem e de outro cálculo igual, têm o mesmo resumo")]
    public void SemAssinantes_MesmosDadosEmOutraOrdem_MesmoResumo()
    {
        CalculoDaClassificacao outro = ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Concluida(), numero: 2);

        string resumo = ResumoDoDocumento.SemAssinantes(outro, [SegundoParecer, PrimeiroParecer], new NomeCompleto(), [.. Nomes.Reverse()]);

        resumo.Should().Be(Base).And.MatchRegex("^[0-9a-f]{64}$");
    }

    [Fact(DisplayName = "Outro resultado do cálculo muda o resumo")]
    public void SemAssinantes_OutroResultado_MudaOResumo()
    {
        ClassificacaoConcluida concluida = ApoioDoCalculoDaClassificacao.Concluida();
        CalculoDaClassificacao outro = ApoioDoCalculoDaClassificacao.Registrar(concluida with
        {
            ListasDeEspera = [.. concluida.ListasDeEspera.Select(static lista => lista with { Modalidades = [] })],
        });

        ResumoDoDocumento.SemAssinantes(outro, [PrimeiroParecer, SegundoParecer], new NomeCompleto(), Nomes).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Outra versão da configuração muda o resumo, mesmo com o mesmo resultado")]
    public void SemAssinantes_OutraVersaoDaConfiguracao_MudaOResumo()
    {
        CalculoDaClassificacao outro = CalculoDaClassificacao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(ApoioDoCalculoDaClassificacao.Processo, "resultado-preliminar", 2), 1,
            new(Identidade(9999), ApoioDoCalculoDaClassificacao.Etapa, ApoioDoCalculoDaClassificacao.ResumoDeTeste),
            ApoioDoCalculoDaClassificacao.Concluida(), new("conta-do-ceps", null, ApoioDoCalculoDaClassificacao.Instante));

        outro.ResumoDoResultado.Should().Be(Calculo.ResumoDoResultado);
        ResumoDoDocumento.SemAssinantes(outro, [PrimeiroParecer, SegundoParecer], new NomeCompleto(), Nomes).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Outra versão do modelo muda o resumo, e o resumo de hoje usa a versão atual da classificação")]
    public void SemAssinantes_OutraVersaoDoModelo_MudaOResumo()
    {
        string NaVersao(int versao) => ResumoDoDocumento.SemAssinantes(
            Calculo, [PrimeiroParecer, SegundoParecer], new NomeCompleto(), Nomes, versao);

        NaVersao(VersaoDoModeloDoDocumento.DaClassificacao).Should().Be(Base);
        NaVersao(1).Should().NotBe(Base, "o documento gerado sem as planilhas não vale para a versão do modelo que as tem");
        NaVersao(VersaoDoModeloDoDocumento.DaClassificacao + 1).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Um parecer válido diferente muda o resumo")]
    public void SemAssinantes_OutroParecer_MudaOResumo()
    {
        Resumo(pareceres: [PrimeiroParecer]).Should().NotBe(Base);
        Resumo(pareceres: [PrimeiroParecer, Identidade(503)]).Should().NotBe(Base);
    }

    [Fact(DisplayName = "Cada forma de publicar o nome, e cada regra de abreviação, dá um resumo diferente")]
    public void SemAssinantes_OutrosCamposPublicos_MudaOResumo()
    {
        string[] resumos =
        [
            Base, Resumo(new SemNome()), Resumo(new NomeAbreviado(RegrasDeNomeAbreviado.Vigente)), Resumo(new NomeAbreviado("outra_regra")),
        ];

        resumos.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Trocar só a preferência pelo nome social muda o resumo")]
    public void SemAssinantes_OutraPreferenciaPeloNomeSocial_MudaOResumo() =>
        Resumo(nomes: [.. Nomes.Select(static n => n.DadoCodigo == "PREFERE_NOME_SOCIAL" ? n with { Valor = "true" } : n)]).Should().NotBe(Base);

    [Fact(DisplayName = "Mudar um nome, o dado em que ele está ou a inscrição dele muda o resumo")]
    public void SemAssinantes_OutroNomeGravado_MudaOResumo()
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
    public void SemAssinantes_NomePassaACifrado_MudaOResumo()
    {
        string cifra = Convert.ToBase64String(Encoding.UTF8.GetBytes(Nomes[0].Valor));

        Resumo(nomes: [Nomes[0] with { Valor = cifra, Cifrado = true }, .. Nomes[1..]]).Should().NotBe(Base);
    }

    [Fact(DisplayName = "O resumo com os assinantes muda com os dados, a pessoa, o nome e a posição, e só com eles")]
    public void ComAssinantes_CadaDiferenca_MudaOResumo()
    {
        AssinanteApto betina = new(1, "conta-ficticia-a", "Betina Fictícia");
        AssinanteApto breno = new(2, "conta-ficticia-b", "Breno Fictício");
        string[] resumos =
        [
            ResumoDoDocumento.ComAssinantes(Base, [betina, breno]),
            ResumoDoDocumento.ComAssinantes(Resumo(new SemNome()), [betina, breno]),
            ResumoDoDocumento.ComAssinantes(Base, [betina]),
            ResumoDoDocumento.ComAssinantes(Base, [betina, breno with { Codigo = "conta-ficticia-c" }]),
            ResumoDoDocumento.ComAssinantes(Base, [betina, breno with { Nome = "Breno Fictício de Souza" }]),
            ResumoDoDocumento.ComAssinantes(Base, [betina, breno with { Posicao = 3 }]),
        ];

        resumos.Should().OnlyHaveUniqueItems().And.OnlyContain(static resumo => resumo.Length == 64);
        ResumoDoDocumento.ComAssinantes(Resumo(), [betina, breno]).Should().Be(resumos[0]);
    }

    [Fact(DisplayName = "Não há resumo de um documento que ninguém assina")]
    public void ComAssinantes_SemNinguem_Falha() =>
        FluentActions.Invoking(static () => ResumoDoDocumento.ComAssinantes(Base, [])).Should().Throw<ArgumentException>();

    [Fact(DisplayName = "O texto do nome gravado mostra só a inscrição")]
    public void ToString_NomeGravado_SemOValor() => Nomes[0].ToString().Should().Be($"Inscrição {Fernanda}");

    private static string Resumo(FormaDoNomePublico? forma = null, Guid[]? pareceres = null, NomeGravado[]? nomes = null) =>
        ResumoDoDocumento.SemAssinantes(Calculo, pareceres ?? [PrimeiroParecer, SegundoParecer], forma ?? new NomeCompleto(), nomes ?? Nomes);
}
