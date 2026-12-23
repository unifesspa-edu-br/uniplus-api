namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ReservaDeVagasDeTeste;

/// <summary>
/// O enquadramento da condição de homologação avaliado sobre a inscrição enviada (UNI-REQ-0265): pela resposta que o
/// formulário coleta, pelo dado calculado pelo sistema e pela modalidade de cada opção de curso.
/// </summary>
public sealed class EnquadramentoDaInscricaoTests
{
    private static readonly DateOnly DataDaRetificacao = new(2026, 12, 1);
    private static readonly HashSet<string> SemLbPpi = ["AC", "AC_PCD", "LI_EP", "LB_EP", "LI_PPI", "LI_Q", "LB_Q", "LI_PCD", "LB_PCD"];

    [Theory(DisplayName = "Pela resposta coletada: quem não respondeu que concorre como PPI não se enquadra")]
    [InlineData(true, Ternario.Verdadeiro)]
    [InlineData(false, Ternario.Falso)]
    public void RespostaColetada_DecideOEnquadramento(bool ppi, Ternario esperado)
    {
        EnquadramentoDaInscricao apurado = Avaliar(Contexto(), Condicao("CONCORRER_PPI", Operador.Igual, true), Lida(Cotista(ppi)));

        apurado.PorCondicao.Should().BeEquivalentTo(new[] { new[] { esperado } });
    }

    [Fact(DisplayName = "O dado que a versão fixada da inscrição não coleta deixa o enquadramento indeterminado")]
    public void DadoQueAVersaoNaoColeta_Indeterminado()
    {
        EnquadramentoDaInscricao apurado = Avaliar(Contexto(), Condicao("USA_A_NOTA_DO_ENEM", Operador.Igual, true), Lida(Cotista(ppi: true)));

        apurado.PorCondicao[0][0].Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "A faixa etária citada só pelo enquadramento é calculada com a data da versão que a introduziu e vai à gravação")]
    public void FaixaEtariaNaoGravada_CalculaComADataDaVersaoEVaiAGravacao()
    {
        RespostasLidas lida = Lida(Cotista(ppi: false, nascimento: new DateOnly(1960, 1, 10)));

        EnquadramentoDaInscricao apurado = Avaliar(Contexto(comDataDeNascimento: true), Condicao("FAIXA_ETARIA", Operador.MaiorIgual, 60), lida,
            [new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", DataDaRetificacao, null)]);

        apurado.PorCondicao[0][0].Should().Be(Ternario.Verdadeiro);
        apurado.CalculadosAGravar.Should().ContainSingle().Which.Should().BeEquivalentTo(new { lida.InscricaoId, RevisaoLida = 3, DadoCodigo = "FAIXA_ETARIA", DataDeReferencia = DataDaRetificacao });
        apurado.CalculadosAGravar[0].Valor.GetInt32().Should().Be(66);
    }

    [Fact(DisplayName = "A faixa etária já gravada na inscrição prevalece sobre a data da versão e não vai à gravação")]
    public void FaixaEtariaGravada_Prevalece()
    {
        RespostasLidas lida = Lida(Cotista(ppi: false, nascimento: new DateOnly(1960, 1, 10)), faixaEtariaGravada: 30);

        EnquadramentoDaInscricao apurado = Avaliar(Contexto(comDataDeNascimento: true), Condicao("FAIXA_ETARIA", Operador.MaiorIgual, 60), lida,
            [new DatasDeReferenciaDosDados.DataDoDado("FAIXA_ETARIA", DataDaRetificacao, null)]);

        apurado.PorCondicao[0][0].Should().Be(Ternario.Falso);
        apurado.CalculadosAGravar.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem data de referência em nenhuma versão, a faixa etária não gravada fica indeterminada e nada vai à gravação")]
    public void FaixaEtariaSemDataDeReferencia_Indeterminada()
    {
        EnquadramentoDaInscricao apurado = Avaliar(Contexto(comDataDeNascimento: true), Condicao("FAIXA_ETARIA", Operador.MaiorIgual, 60),
            Lida(Cotista(ppi: false, nascimento: new DateOnly(1960, 1, 10))));

        apurado.PorCondicao[0][0].Should().Be(Ternario.Indeterminado);
        apurado.CalculadosAGravar.Should().BeEmpty();
    }

    [Theory(DisplayName = "Pela modalidade: com duas opções, vale a leitura da exigência de documento, sobre a união das ofertas")]
    [InlineData(true, false, true, "MODALIDADE", Operador.AlgumDe, Ternario.Verdadeiro)]
    [InlineData(false, true, true, "MODALIDADE", Operador.AlgumDe, Ternario.Verdadeiro)]
    [InlineData(true, false, false, "MODALIDADE", Operador.AlgumDe, Ternario.Falso)]
    [InlineData(true, false, true, "MODALIDADE", Operador.NenhumDe, Ternario.Falso)]
    [InlineData(true, false, true, "MODALIDADE_SEGUNDA_OPCAO", Operador.AlgumDe, Ternario.Falso)]
    [InlineData(false, true, true, "MODALIDADE_SEGUNDA_OPCAO", Operador.AlgumDe, Ternario.Verdadeiro)]
    public void ModalidadeDeCadaOpcao_DecideOEnquadramento(bool naPrimeira, bool naSegunda, bool ppi, string dado, Operador operador, Ternario esperado)
    {
        ContextoDaVersaoFixada contexto = Contexto() with
        {
            ConfiguracaoDaPrimeiraOpcao = Configuracao(derivaModalidade: true, modalidades: naPrimeira ? null : SemLbPpi),
            ConfiguracaoDaSegundaOpcao = Configuracao(derivaModalidade: true, modalidades: naSegunda ? null : SemLbPpi),
        };

        EnquadramentoDaInscricao apurado = Avaliar(contexto, Condicao(dado, operador, new[] { "LB_PPI" }), Lida(Cotista(ppi)));

        apurado.PorCondicao[0][0].Should().Be(esperado);
    }

    [Fact(DisplayName = "Só se leem os campos de que o enquadramento depende e o derivado do sistema que ele cita")]
    public void Pedidas_SaoAsDependenciasDoEnquadramento()
    {
        DadosCitadosNaVersaoFixada citados = DadosCitados(Contexto(comDataDeNascimento: true), Condicao("FAIXA_ETARIA", Operador.MaiorIgual, 60));

        citados.Pedidas.Dados.Should().BeEquivalentTo(["FAIXA_ETARIA", DataDeNascimento]);
        citados.Pedidas.SubitensPorGrupo.Should().BeEmpty();
        citados.CalculaDadoDeData.Should().BeTrue();
    }

    [Fact(DisplayName = "Do grupo, só se leem os subitens que o enquadramento cita e os que decidem se eles aparecem")]
    public void Pedidas_DoGrupo_SoOsSubitensCitadosEOQueOsExibe()
    {
        PredicadoDnf quandoTrabalha = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(
            "TRABALHA_NO_CAMPO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DefinicaoGrupo familia = new("FAMILIA_INSCRICAO", null, Obrigatoriedade.Sempre, 0, null,
            [new DefinicaoItem("TRABALHA_NO_CAMPO", null, Obrigatoriedade.Sempre, []), new DefinicaoItem("PROPRIEDADE_RURAL", quandoTrabalha, Obrigatoriedade.Sempre, []),
                new DefinicaoItem("NOME_MEMBRO_FAMILIA", null, Obrigatoriedade.Sempre, [])], incluiCandidato: false);
        DefinicaoFormulario definicao = new([new DefinicaoPagina(Pagina, null, [], [familia])], [],
            [], [new DefinicaoAgregado("PROPRIEDADE_NA_FAMILIA", "FAMILIA_INSCRICAO", "PROPRIEDADE_RURAL", OperacaoAgregado.Existe)]);
        ContextoDaVersaoFixada contexto = Contexto() with { Configuracao = Configuracao(derivaModalidade: false) with { Definicao = definicao } };

        RespostasPedidas pedidas = DadosCitados(contexto, Condicao("PROPRIEDADE_NA_FAMILIA", Operador.Igual, true)).Pedidas;

        pedidas.SubitensPorGrupo.Keys.Should().Equal("FAMILIA_INSCRICAO");
        pedidas.SubitensPorGrupo["FAMILIA_INSCRICAO"].Should().BeEquivalentTo(["PROPRIEDADE_RURAL", "TRABALHA_NO_CAMPO"]);
    }

    [Fact(DisplayName = "No grupo que inclui o candidato, a idade do membro pede também o parentesco e a data de nascimento do candidato")]
    public void Pedidas_GrupoQueIncluiOCandidato_PedeOParentescoEONascimentoDoCandidato()
    {
        DefinicaoGrupo familia = new("FAMILIA_INSCRICAO", null, Obrigatoriedade.Sempre, 1, null,
            [new DefinicaoItem(CandidatoComoMembro.DadoParentesco, null, Obrigatoriedade.Sempre, []), new DefinicaoItem(IdadeDoMembro.Nascimento, null, Obrigatoriedade.Sempre, [])],
            incluiCandidato: true);
        DefinicaoFormulario definicao = new([new DefinicaoPagina(Pagina, null, [], [familia])], [],
            [], [new DefinicaoAgregado("MAIOR_IDADE_NA_FAMILIA", "FAMILIA_INSCRICAO", IdadeDoMembro.Maioridade, OperacaoAgregado.Existe)]);
        ContextoDaVersaoFixada contexto = Contexto() with { Configuracao = Configuracao(derivaModalidade: false) with { Definicao = definicao } };

        RespostasPedidas pedidas = DadosCitados(contexto, Condicao("MAIOR_IDADE_NA_FAMILIA", Operador.Igual, true)).Pedidas;

        pedidas.SubitensPorGrupo["FAMILIA_INSCRICAO"].Should().BeEquivalentTo(
            [IdadeDoMembro.Maioridade, IdadeDoMembro.Nascimento, CandidatoComoMembro.DadoParentesco]);
        pedidas.Dados.Should().Contain("DATA_NASCIMENTO");
    }

    [Fact(DisplayName = "O parentesco pede também o subitem que decide sua exibição")]
    public void Pedidas_ParentescoComExibicaoCondicional_PedeOSubitemCitado()
    {
        PredicadoDnf quandoMora = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(
            "MORA_COM_O_CANDIDATO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DefinicaoGrupo familia = new("FAMILIA_INSCRICAO", null, Obrigatoriedade.Sempre, 1, null,
            [new("MORA_COM_O_CANDIDATO", null, Obrigatoriedade.Sempre, []), new(CandidatoComoMembro.DadoParentesco, quandoMora, Obrigatoriedade.Sempre, []),
                new("PROPRIEDADE_RURAL", null, Obrigatoriedade.Sempre, [])], incluiCandidato: true);
        DefinicaoFormulario definicao = new([new DefinicaoPagina(Pagina, null, [], [familia])], [], [],
            [new DefinicaoAgregado("PROPRIEDADE_NA_FAMILIA", "FAMILIA_INSCRICAO", "PROPRIEDADE_RURAL", OperacaoAgregado.Existe)]);
        ContextoDaVersaoFixada contexto = Contexto() with { Configuracao = Configuracao(derivaModalidade: false) with { Definicao = definicao } };
        RespostasPedidas pedidas = DadosCitados(contexto, Condicao("PROPRIEDADE_NA_FAMILIA", Operador.Igual, true)).Pedidas;

        pedidas.SubitensPorGrupo["FAMILIA_INSCRICAO"].Should().BeEquivalentTo(["MORA_COM_O_CANDIDATO", CandidatoComoMembro.DadoParentesco, "PROPRIEDADE_RURAL"]);
    }

    [Fact(DisplayName = "O agregado considera os subitens lidos sem exigir os demais")]
    public void Avaliar_GrupoComSubitemObrigatorioNaoLido_ApuraOAgregado()
    {
        PredicadoDnf quandoTrabalha = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(
            "TRABALHA_NO_CAMPO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        DefinicaoGrupo familia = new("FAMILIA_INSCRICAO", null, Obrigatoriedade.Sempre, 0, null,
            [new DefinicaoItem("TRABALHA_NO_CAMPO", null, Obrigatoriedade.Sempre, []),
                new DefinicaoItem("PROPRIEDADE_RURAL", quandoTrabalha, Obrigatoriedade.Sempre, []),
                new DefinicaoItem("NOME_MEMBRO_FAMILIA", null, Obrigatoriedade.Sempre, [])], incluiCandidato: false);
        DefinicaoFormulario definicao = new([new DefinicaoPagina(Pagina, null, [], [familia])], [],
            [], [new DefinicaoAgregado("PROPRIEDADE_NA_FAMILIA", "FAMILIA_INSCRICAO", "PROPRIEDADE_RURAL", OperacaoAgregado.Existe)]);
        ContextoDaVersaoFixada contexto = Contexto() with { Configuracao = Configuracao(derivaModalidade: false) with { Definicao = definicao } };

        EnquadramentoDaInscricao apurado = Avaliar(contexto, Condicao("PROPRIEDADE_NA_FAMILIA", Operador.Igual, true), LidaComFamilia());

        apurado.PorCondicao[0][0].Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "O grupo reconhece o candidato ao apurar propriedade sem pedir nascimento")]
    public void Avaliar_GrupoComCandidatoEPropriedade_ApuraSemNascimento()
    {
        DefinicaoGrupo familia = new("FAMILIA_INSCRICAO", null, Obrigatoriedade.Sempre, 1, null,
            [new(CandidatoComoMembro.DadoParentesco, null, Obrigatoriedade.Sempre, []),
                new("PROPRIEDADE_RURAL", null, Obrigatoriedade.Sempre, []), new("NOME_MEMBRO_FAMILIA", null, Obrigatoriedade.Sempre, [])], true);
        DefinicaoFormulario definicao = new([new DefinicaoPagina(Pagina, null, [], [familia])], [], [],
            [new DefinicaoAgregado("PROPRIEDADE_NA_FAMILIA", "FAMILIA_INSCRICAO", "PROPRIEDADE_RURAL", OperacaoAgregado.Existe)]);
        ContextoDaVersaoFixada contexto = Contexto() with { Configuracao = Configuracao(derivaModalidade: false) with { Definicao = definicao } };
        DadosCitadosNaVersaoFixada citados = DadosCitados(contexto, Condicao("PROPRIEDADE_NA_FAMILIA", Operador.Igual, true));

        citados.Pedidas.SubitensPorGrupo["FAMILIA_INSCRICAO"].Should().BeEquivalentTo(["PROPRIEDADE_RURAL", CandidatoComoMembro.DadoParentesco]);
        citados.Pedidas.Dados.Should().NotContain("DATA_NASCIMENTO");
        Avaliar(contexto, Condicao("PROPRIEDADE_NA_FAMILIA", Operador.Igual, true), LidaComCandidato()).PorCondicao[0][0].Should().Be(Ternario.Verdadeiro);
    }

    private static RespostasLidas LidaComCandidato()
    {
        Dictionary<string, JsonElement> respostas = new()
        {
            [CandidatoComoMembro.DadoParentesco] = JsonSerializer.SerializeToElement(CandidatoComoMembro.ProprioCandidato),
            ["PROPRIEDADE_RURAL"] = JsonSerializer.SerializeToElement(true)
        };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["FAMILIA_INSCRICAO"] = [new("1", respostas)] };
        return new(Guid.CreateVersion7(), 3, FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio, null));
    }

    private static RespostasLidas LidaComFamilia()
    {
        Dictionary<string, JsonElement> respostas = new() { ["TRABALHA_NO_CAMPO"] = JsonSerializer.SerializeToElement(true), ["PROPRIEDADE_RURAL"] = JsonSerializer.SerializeToElement(true) };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["FAMILIA_INSCRICAO"] = [new("1", respostas)] };
        return new(Guid.CreateVersion7(), 3, FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []), new Dictionary<string, JsonElement>(),
            new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio, null));
    }

    private static EnquadramentoDaInscricao Avaliar(ContextoDaVersaoFixada contexto, CondicaoDeHomologacao condicao,
        RespostasLidas lida, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>? datas = null) =>
        EnquadramentoDaInscricao.De(Regra(condicao), DadosCitados(contexto, condicao).Resolver(lida, envio: null, datas ?? [], new Dictionary<string, DadoResolvido>()));

    private static DadosCitadosNaVersaoFixada DadosCitados(ContextoDaVersaoFixada contexto, CondicaoDeHomologacao condicao) =>
        new(contexto, new(EnquadramentoDaInscricao.DadosCitados(Regra(condicao)), [], []));

    private static RegraDeHomologacaoDasInscricoes Regra(CondicaoDeHomologacao condicao) =>
        RegraDeHomologacaoDasInscricoes.Declarar(null, [AlternativaDeCondicoes.Declarar([condicao]).Value!]);

    private static CondicaoDeHomologacao Condicao<T>(string dado, Operador operador, T valor) =>
        CondicaoDeHomologacao.Declarar("RESULTADO_NO_RETORNO_DO_INEP", 2024, null, PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(dado, operador, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!).Value!;

    private static ContextoDaVersaoFixada Contexto(bool comDataDeNascimento = false)
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true, comDataDeNascimento: comDataDeNascimento);
        return new([], new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), RespostasAdmitidasVazias(), configuracao, configuracao, null, []);
    }

    private static Dictionary<string, JsonElement> Cotista(bool ppi, DateOnly? nascimento = null)
    {
        Dictionary<string, JsonElement> respostas = Respostas(ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: ppi, q: false, renda: true);
        if (nascimento is { } dia) respostas[DataDeNascimento] = JsonSerializer.SerializeToElement(dia.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        return respostas;
    }

    private static RespostasLidas Lida(Dictionary<string, JsonElement> respostas, int? faixaEtariaGravada = null) =>
        new(Guid.CreateVersion7(), 3, FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            faixaEtariaGravada is { } faixa ? new Dictionary<string, JsonElement> { ["FAIXA_ETARIA"] = JsonSerializer.SerializeToElement(faixa) } : [],
            new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio,
            faixaEtariaGravada is null ? null : new Dictionary<string, DateOnly> { ["FAIXA_ETARIA"] = new(2020, 1, 1) }));

    private static RespostasAdmitidas RespostasAdmitidasVazias() => new(
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);
}
