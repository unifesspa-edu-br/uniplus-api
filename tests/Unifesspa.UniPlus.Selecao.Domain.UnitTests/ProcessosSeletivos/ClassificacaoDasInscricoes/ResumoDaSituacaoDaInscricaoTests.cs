namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ResumoDaSituacaoDaInscricaoTests
{
    private static readonly EliminacaoAtingida PeloCorte = new(0, Corte.Regra, Corte.Parametros);
    private static readonly EliminacaoAtingida PelaFalta = new(1, Falta.Regra, Falta.Parametros);
    private static readonly EdicaoDoEnemComparada Eliminada = new(ComNota(380m, 2024), new(380.00m, 380.00m, false), [PeloCorte]);
    private static readonly EdicaoDoEnemComparada Valida = new(ComNota(800m, 2025), new(800.00m, 800.00m, false), []);
    private static readonly EdicaoDoEnemUsada Usada = new(Valida, MotivoDaEscolhaDaEdicao.SoUmaEdicaoValida, null);
    private static readonly ParticipacaoNaClassificacao Participacao = new(
        Identidade(Leandro), 1, ["AC"], new([Eliminada, Valida], Usada), new(920.00m, 800.00m, true), new(1, Identidade(Leandro), null, null), false);
    private static readonly ClassificacaoDaOferta Oferta = new(
        Identidade(1), [Participacao], [new("AC", 1, 1, 0, 0, 0, null)], [new(1, Identidade(Leandro), "AC", "AC")], null);
    private static readonly ClassificacaoDaOferta OutroCurso = Oferta with { OfertaCursoOrigemId = Identidade(2), Participacoes = [Participacao with { NumeroDaOpcao = 2 }] };

    /// <summary>A mesma situação da pessoa, com uma única diferença de cada vez no que o resumo registra.</summary>
    private static readonly ClassificacaoDaOferta[] CadaDiferencaNaSituacao =
    [
        Oferta with { OfertaCursoOrigemId = Identidade(2) },
        Com(Participacao with { NumeroDaOpcao = 2 }),
        Com(Participacao with { Nota = null }),
        Com(Participacao with { Nota = new(920.01m, 800m, true) }),
        Com(Participacao with { Nota = new(920m, 800.01m, true) }),
        Com(Participacao with { Nota = new(920m, 800m, false) }),
        ComAEliminada(Eliminada with { Edicao = ComNota(380m, 2023) }),
        ComAEliminada(Eliminada with { Edicao = SemResultado(2024) }),
        ComAEliminada(Eliminada with { Nota = new(381m, 380m, false) }),
        ComAEliminada(Eliminada with { Edicao = FaltandoARedacao(2024) }),
        Com(Participacao with { Edicoes = new([Eliminada, Valida], null) }),
        Com(Participacao with { Edicoes = new([Valida], Usada) }),
        ComAEliminada(Eliminada with { Eliminacoes = [] }),
        ComAEliminada(Eliminada with { Eliminacoes = [PeloCorte, PelaFalta] }),
        ComARegra(PeloCorte with { Regra = Regra(Falta.Regra.Codigo) }),
        ComARegra(PeloCorte with { Regra = Regra(Corte.Regra.Codigo, "v2") }),
    ];

    /// <summary>O mesmo, com uma única diferença de cada vez no que depende das outras pessoas ou da forma de declarar o processo.</summary>
    private static readonly ClassificacaoDaOferta[] CadaDiferencaForaDaSituacao =
    [
        Com(Participacao with { Posicao = new(2, Identidade(Leandro), null, null) }),
        Com(Participacao with { Posicao = new(1, Identidade(Leandro), null, new(1, "DESEMPATE_MAIOR_IDADE", "v1", null)) }),
        Com(Participacao with { Posicao = new(1, Identidade(Leandro), 1, null) }),
        Com(Participacao with { EmDisputaPelaUltimaVaga = true }),
        Com(Participacao with { Nota = new(920.0000m, 800m, true) }),
        Com(Participacao with { Edicoes = new([Eliminada, Valida], Usada with { Motivo = MotivoDaEscolhaDaEdicao.MaiorNota }) }),
        Com(Participacao with { Edicoes = new([Eliminada, Valida], Usada with { AreaQueDecidiu = AreaDoEnem.Redacao }) }),
        ComAEliminada(Eliminada with { Nota = new(380m, 379m, true) }),
        ComARegra(PeloCorte with { Posicao = 3 }),
        Oferta with { Vagas = [new("AC", 1, 0, 1, 0, 0, null)], Preenchidas = [] },
    ];

    [Fact(DisplayName = "O resumo registra só a situação da pessoa e a versão do formato, sem a versão do cálculo")]
    public void De_SituacaoConhecida_RegistraOsCamposDoResumo()
    {
        JsonObject conteudo = JsonNode.Parse($$$"""
            {"versaoDoFormato": 1, "ofertas": [{
              "oferta": "{{{Identidade(1)}}}", "opcao": 1, "situacao": "Classificavel",
              "nota": "920.0000", "notaSemAcrescimo": "800.0000", "acrescimoAplicado": true,
              "edicoes": [
                {"edicao": "2024", "situacao": "Eliminada", "valorComparado": "380.0000", "faltouARedacao": false, "usada": false,
                 "eliminacoes": [{"regra": "{{{Corte.Regra.Codigo}}}", "versao": "v1",
                                  "parametros": {"area": "{{{AreaDoEnem.Redacao}}}", "minimo": "400.0000000000000000000000000000"}}]},
                {"edicao": "2025", "situacao": "Valida", "valorComparado": "800.0000", "faltouARedacao": false, "usada": true,
                 "eliminacoes": []}]}]}
            """)!.AsObject();

        De(Oferta).Should().Be(HashCanonicalComputer.ComputeSha256Hex(HashCanonicalComputer.ComputeSnapshotBytes(conteudo)));
    }

    [Fact(DisplayName = "O resumo com todos os tipos de parâmetros mantém o mesmo SHA-256")]
    public void De_TodosOsTiposDeParametros_MantemResumo()
    {
        EliminacaoAtingida[] eliminacoes =
        [
            PeloCorte,
            PeloCorte with { Parametros = new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 400m) },
            PeloCorte with { Parametros = new ParametrosEliminacaoPorAusenciaNaEtapa(EtapaDoEnem.Id) },
            PeloCorte with { Parametros = new ParametrosEliminacaoPorZeroEmAreaDoEnem() },
            PeloCorte with { Parametros = new ParametrosEliminacaoPorFaltaEmDiaDeProvaDoEnem() },
        ];

        DasEliminacoes(eliminacoes).Should().Be("02f0f072885255aaa81f7aca2a08f0c8fcdd9ebff2edd460d87a66fb53c30064");
    }

    [Fact(DisplayName = "Cada diferença na situação da pessoa muda o resumo")]
    public void De_CadaDiferencaNaSituacao_MudaOResumo()
    {
        string[] resumos = [De(Oferta), De(Oferta, OutroCurso), .. CadaDiferencaNaSituacao.Select(static oferta => De(oferta))];

        resumos.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Posição, empate, critério que desempatou, disputa, vaga, motivo da escolha, área do desempate, valor da edição sem o acréscimo e posição da regra não mudam o resumo")]
    public void De_DiferencasForaDaSituacao_MesmoResumo() =>
        CadaDiferencaForaDaSituacao.Select(static oferta => De(oferta)).Should().AllBe(De(Oferta));

    [Fact(DisplayName = "A lista de espera e a situação do preenchimento das vagas não mudam o resumo")]
    public void De_OutraSituacaoDoProcesso_MesmoResumo()
    {
        ListaDeEsperaMontada lista = new(Identidade(1), [new("AC", [new(1, Identidade(Leandro), null)])]);

        ResumoDaSituacaoDaInscricao.De(new ClassificacaoConcluida([Oferta], [lista]))[Identidade(Leandro)].Should().Be(De(Oferta));
        ResumoDaSituacaoDaInscricao.De(new ClassificacaoInterrompidaPorEmpate([Oferta]))[Identidade(Leandro)].Should().Be(De(Oferta));
    }

    [Fact(DisplayName = "A mesma regra com outro parâmetro muda o resumo, mesmo na casa decimal além das da nota")]
    public void De_MesmaRegraComOutroParametro_MudaOResumo()
    {
        ParametrosRegraEliminacao[] parametros =
        [
            Corte.Parametros,
            new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 450m),
            new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Redacao, 400.00001m),
            new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 400m),
            new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 400m),
            new ParametrosEliminacaoPorNotaMinimaNaEtapa(EtapaDoEnem.Id, 450m),
        ];

        parametros.Select(ComOsParametros).Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Outro identificador da etapa e outras casas decimais do mesmo mínimo não mudam o resumo")]
    public void De_MesmoParametroEmOutraVersaoPublicada_MesmoResumo()
    {
        ComOsParametros(new ParametrosEliminacaoPorNotaMinimaNaEtapa(Identidade(7), 400.00m))
            .Should().Be(ComOsParametros(new ParametrosEliminacaoPorNotaMinimaNaEtapa(Identidade(8), 400m)));
        ComOsParametros(new ParametrosEliminacaoPorAusenciaNaEtapa(Identidade(7)))
            .Should().Be(ComOsParametros(new ParametrosEliminacaoPorAusenciaNaEtapa(Identidade(8))));
    }

    [Fact(DisplayName = "A mesma regra duas vezes conta duas vezes, em qualquer ordem, e mudar o parâmetro de uma delas muda o resumo")]
    public void De_MesmaRegraDuasVezes_ContaCadaOcorrencia()
    {
        EliminacaoAtingida outroMinimo = new(1, Corte.Regra, new ParametrosEliminacaoPorCorteEmAreaDoEnem(AreaDoEnem.Matematica, 400m));

        string diferentes = DasEliminacoes(PeloCorte, outroMinimo);
        string iguais = DasEliminacoes(PeloCorte, PeloCorte with { Posicao = 1 });

        DasEliminacoes(outroMinimo, PeloCorte).Should().Be(diferentes);
        new[] { diferentes, iguais, DasEliminacoes(PeloCorte) }.Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "A ordem dos cursos na classificação não muda o resumo")]
    public void De_CursosEmOutraOrdem_MesmoResumo() => De(OutroCurso, Oferta).Should().Be(De(Oferta, OutroCurso));

    [Fact(DisplayName = "A ordem das regras de eliminação no processo não muda o resumo")]
    public void De_RegrasEmOutraOrdem_MesmoResumo() =>
        DeQuemFaltouARedacao(Falta, Corte).Should().Be(DeQuemFaltouARedacao(Corte, Falta));

    [Fact(DisplayName = "Concorrer em outra modalidade e perder a vaga para outra pessoa não mudam o resumo")]
    public void De_OutraModalidadeEOutrasPessoas_MesmoResumo()
    {
        PessoaNoCalculo helena = Pessoa(Helena, ComNota(700m));

        string comVaga = DeHelena(helena);
        string semVaga = DeHelena(helena.Concorrendo("AC LI_EP"), Pessoa(Marlene, ComNota(750m)), Pessoa(Fernanda, ComNota(800m)));

        semVaga.Should().Be(comVaga);
    }

    [Fact(DisplayName = "Há um resumo por inscrição, e situações iguais dão o mesmo resumo")]
    public void De_VariasInscricoes_UmResumoPorInscricao()
    {
        ClassificacaoDaOferta comDuas = Oferta with { Participacoes = [Participacao, Participacao with { InscricaoId = Identidade(Helena) }] };

        IReadOnlyDictionary<Guid, string> resumos = ResumoDaSituacaoDaInscricao.De(new ClassificacaoInterrompidaPorEmpate([comDuas]));

        resumos.Keys.Should().BeEquivalentTo([Identidade(Leandro), Identidade(Helena)]);
        resumos.Values.Should().AllBe(De(Oferta)).And.OnlyContain(static resumo => HashCanonicalComputer.IsValidHashShape(resumo));
    }

    private static ClassificacaoDaOferta Com(ParticipacaoNaClassificacao participacao) => Oferta with { Participacoes = [participacao] };

    private static ClassificacaoDaOferta ComAEliminada(EdicaoDoEnemComparada eliminada) =>
        Com(Participacao with { Edicoes = new([eliminada, Valida], Usada) });

    private static ClassificacaoDaOferta ComARegra(EliminacaoAtingida eliminacao) => ComAEliminada(Eliminada with { Eliminacoes = [eliminacao] });

    private static string ComOsParametros(ParametrosRegraEliminacao parametros) => De(ComARegra(PeloCorte with { Parametros = parametros }));

    private static string DasEliminacoes(params EliminacaoAtingida[] eliminacoes) => De(ComAEliminada(Eliminada with { Eliminacoes = eliminacoes }));

    private static string De(params ClassificacaoDaOferta[] ofertas) =>
        ResumoDaSituacaoDaInscricao.De(new ClassificacaoInterrompidaPorEmpate(ofertas))[Identidade(Leandro)];

    private static string DeQuemFaltouARedacao(params RegraEliminacao[] regras) =>
        Calcular(Avaliacao(regras), Pessoa(Helena, FaltandoARedacao()))[Identidade(Helena)];

    private static string DeHelena(params PessoaNoCalculo[] pessoas) => Calcular(Avaliacao(Corte), pessoas)[Identidade(Helena)];

    // Um curso com uma vaga na ampla concorrência e uma na cota de escola pública.
    private static IReadOnlyDictionary<Guid, string> Calcular(AvaliacaoDeclarada avaliacao, params PessoaNoCalculo[] pessoas) =>
        ResumoDaSituacaoDaInscricao.De(ClassificacaoDoProcesso
            .Calcular(RegrasDaClassificacaoDoProcesso.Da(avaliacao, OfertasDeTeste.Vagas([new("AC", 1), new("LI_EP", 1)])), pessoas)
            .Should().BeAssignableTo<ClassificacaoCalculada>().Which);
}
