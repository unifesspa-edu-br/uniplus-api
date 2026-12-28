namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ResumoDasEntradasTests
{
    private static readonly Guid Versao = Identidade(900);
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);
    private static readonly decimal[] Notas = [800m, 700m, 600m, 500m, 400m];
    private static readonly PessoaNoCalculo Maria = Inscrita(Helena).Com(Valor(true));

    /// <summary>A mesma pessoa com uma única diferença de cada vez, pelo campo que muda.</summary>
    public static TheoryData<string> CadaDiferenca => [.. Diferencas.Keys];

    private static readonly Dictionary<string, PessoaNoCalculo> Diferencas = new(StringComparer.Ordinal)
    {
        ["InscricaoId"] = ComDados(static dados => dados with { InscricaoId = Identidade(Leandro) }),
        ["NumeroInscricao"] = ComDados(static dados => dados with { NumeroInscricao = "99999999" }),
        ["Opcoes: lista de espera"] = ComDados(static dados => dados with { Opcoes = OpcoesDeCursoDaInscricao.Reidratar(CursoA, CursoB, CursoB) }),
        ["Opcoes: ordem"] = ComDados(static dados => dados with { Opcoes = OpcoesDeCursoDaInscricao.Reidratar(CursoB, CursoA) }),
        ["Opcoes: sem a segunda"] = ComDados(static dados => dados with { Opcoes = OpcoesDeCursoDaInscricao.Reidratar(CursoA, null) }),
        ["ModalidadesPorOferta"] = Maria.Concorrendo("AC LB_PPI"),
        ["ModalidadesPorOferta: só na 2ª opção"] = ComDados(static dados => dados with
        {
            ModalidadesPorOferta = new Dictionary<Guid, IReadOnlySet<string>> { [CursoA] = new HashSet<string> { "AC" }, [CursoB] = new HashSet<string> { "LB_PPI" } },
        }),
        ["Edicoes"] = ComDados(static dados => dados with { Edicoes = [] }),
        ["DataDeNascimento"] = Maria.NascidaEm(new DateOnly(1999, 1, 1)),
        ["DataDeNascimento: sem resposta"] = Maria.NascidaEm(null),
        ["Dados: valor"] = Maria.Com(Valor(false)),
        ["Dados: estado"] = Maria.Com(DadoResolvido.NaoInformado()),
        ["Dados: outro estado"] = Maria.Com(DadoResolvido.Indeterminado()),
        ["Dados: código"] = ComDados(static dados => dados with { Dados = new Dictionary<string, DadoResolvido> { ["OUTRO"] = Valor(true) } }),
        ["EdicoesPorOferta: nota de uma área"] = ComEdicao(ComNotas(PesosIguais, [800m, 700m, 600m, 500m, 400.001m])),
        ["EdicoesPorOferta: notas trocadas de área"] = ComEdicao(ComNotas(PesosIguais, [700m, 800m, 600m, 500m, 400m])),
        ["EdicoesPorOferta: pesos"] = ComEdicao(ComNotas([4m, 4m, 4m, 4m, 4m], Notas)),
        ["EdicoesPorOferta: outra edição"] = ComEdicao(ComNotas(PesosIguais, Notas, 2024)),
        ["EdicoesPorOferta: sem resultado"] = ComEdicao(SemResultado()),
        ["EdicoesPorOferta: ausência numa área"] = ComEdicao(ComAusencia()),
        ["EdicoesPorOferta: só na 2ª opção"] = Maria with
        {
            EdicoesPorOferta = new Dictionary<Guid, IReadOnlyList<EdicaoDoEnemNaOferta>> { [CursoA] = Maria.EdicoesPorOferta[CursoA], [CursoB] = [ComNota(500m)] },
        },
    };

    [Theory(DisplayName = "Qualquer diferença no que o cálculo usa muda o resumo")]
    [MemberData(nameof(CadaDiferenca))]
    public void De_UmaDiferenca_MudaOResumo(string diferenca) => De(Diferencas[diferenca]).Should().NotBe(De(Maria));

    [Fact(DisplayName = "Cada diferença dá um resumo próprio")]
    public void De_DiferencasDistintas_ResumosDistintos() => Diferencas.Values.Select(static pessoa => De(pessoa)).Should().OnlyHaveUniqueItems();

    [Fact(DisplayName = "A pessoa reconstruída campo a campo dá o mesmo resumo: um campo novo na entrada não compila aqui até ter a sua diferença acima")]
    public void De_PessoaReconstruida_MesmoResumo()
    {
        (Guid id, string numero, OpcoesDeCursoDaInscricao opcoes, IReadOnlyDictionary<Guid, IReadOnlySet<string>> modalidades,
            IReadOnlyList<EdicaoDoEnemDaNota> edicoes, DateOnly? nascimento, IReadOnlyDictionary<string, DadoResolvido> dados) = Maria.Dados;

        De(new PessoaNoCalculo(new DadosDaInscricaoNoCalculo(id, numero, opcoes, modalidades, edicoes, nascimento, dados), Maria.EdicoesPorOferta))
            .Should().Be(De(Maria));
    }

    [Fact(DisplayName = "Outra versão publicada muda o resumo, e o mesmo conjunto de pessoas em outra ordem não")]
    public void De_VersaoEOrdem()
    {
        PessoaNoCalculo leandro = Inscrita(Leandro);

        ResumoDasEntradas.De(Identidade(901), [Maria]).Should().NotBe(De(Maria));
        De(leandro, Maria).Should().Be(De(Maria, leandro)).And.NotBe(De(Maria));
    }

    [Fact(DisplayName = "A ordem das edições, das modalidades, dos dados e das áreas e as casas da nota não mudam o resumo")]
    public void De_MesmoConteudoEmOutraForma_MesmoResumo()
    {
        PessoaNoCalculo duas = Inscrita(Helena, ComNotas(PesosIguais, Notas, 2024), ComNotas(PesosIguais, Notas)).Concorrendo("AC LB_PPI");
        EdicaoDoEnemNaOferta[] trocadas = [.. duas.EdicoesPorOferta[CursoA].Reverse().Select(static edicao => new EdicaoDoEnemNaOferta(
            edicao.Edicao, edicao.Retorno, new(edicao.Media!.SomaPonderada + 0.000m, edicao.Media.SomaDosPesos),
            [.. edicao.Areas.Reverse().Select(static area => area with { Nota = area.Nota + 0.000m })]))];

        De(Inscrita(Helena, trocadas).Concorrendo("LB_PPI AC")).Should().Be(De(duas));
    }

    [Fact(DisplayName = "O resumo de uma entrada conhecida não muda: trocar um nome ou a forma faria os cálculos gravados parecerem defasados")]
    public void De_EntradaConhecida_MantemOResumo() => De(Maria).Should().Be("0bba1b5c7c1bdb3e65630718f8b812d21e7ed5f17e4d2f1189f208d00c9e04c0");

    [Fact(DisplayName = "A correção muda o resumo só quando muda os valores usados")]
    public void De_NotaCorrigida_ComparaOsValores()
    {
        PessoaNoCalculo anterior = ComEdicao(EdicaoLida(ComNota(600m), false, true));
        PessoaNoCalculo repetida = ComEdicao(EdicaoLida(ComNota(600m), true, true));
        PessoaNoCalculo alterada = ComEdicao(EdicaoLida(ComNota(700m), true, true));

        De(repetida).Should().Be(De(anterior));
        De(alterada).Should().NotBe(De(anterior));
    }

    [Fact(DisplayName = "A correção de quem não tinha resultado muda o resumo")]
    public void De_NotaCorrigidaSemResultadoAnterior_MudaOResumo()
    {
        PessoaNoCalculo anterior = ComEdicao(SemResultado());
        PessoaNoCalculo corrigida = ComEdicao(EdicaoLida(ComNota(600m), true, false));

        De(corrigida).Should().NotBe(De(anterior));
    }

    private static EdicaoDoEnemNaOferta EdicaoLida(EdicaoDoEnemNaOferta nota, bool corrigida, bool comResultado)
    {
        AvaliacaoVigente avaliacao = new(Identidade(Helena), CursoA, "GRUPO", nota.Edicao, SituacaoDaAvaliacao.Apurada, nota.Media, nota.Areas, corrigida);
        EvidenciaDoRetornoDoInep retorno = comResultado ? EvidenciaDoRetornoDoInep.ComResultado(2025) : EvidenciaDoRetornoDoInep.SemResultado(2025);
        return new NotasDaInscricaoNaEdicao(Identidade(Helena), nota.Edicao, retorno, new Dictionary<Guid, AvaliacaoVigente?> { [CursoA] = avaliacao }, [], []).Na(CursoA);
    }

    private static string De(params PessoaNoCalculo[] pessoas) => ResumoDasEntradas.De(Versao, pessoas);

    private static PessoaNoCalculo Inscrita(int numero, params EdicaoDoEnemNaOferta[] edicoes) =>
        PessoasDeTeste.Pessoa(numero, edicoes.Length == 0 ? [ComNotas(PesosIguais, Notas)] : edicoes).Escolhendo(CursoA, CursoB);

    private static PessoaNoCalculo ComDados(Func<DadosDaInscricaoNoCalculo, DadosDaInscricaoNoCalculo> mudar) => Maria with { Dados = mudar(Maria.Dados) };

    private static PessoaNoCalculo ComEdicao(EdicaoDoEnemNaOferta edicao) => Maria with
    {
        EdicoesPorOferta = new Dictionary<Guid, IReadOnlyList<EdicaoDoEnemNaOferta>> { [CursoA] = [edicao], [CursoB] = [edicao] },
    };

    private static EdicaoDoEnemNaOferta ComAusencia()
    {
        EdicaoDoEnemNaOferta presente = ComNotas(PesosIguais, Notas);
        return new(presente.Edicao, presente.Retorno, presente.Media, [.. presente.Areas.Select(static (area, i) => i == 0 ? area with { Situacao = SituacaoDaProvaNoEnem.Ausente } : area)]);
    }
}
