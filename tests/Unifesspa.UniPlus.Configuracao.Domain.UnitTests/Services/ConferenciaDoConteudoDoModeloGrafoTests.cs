namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.ConteudosDoModeloDeTeste;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

/// <summary>
/// O grafo de coleta do conteúdo do modelo: o que as regras citam tem de ser coletado, derivado ou
/// pressuposto, e o campo opcional não alimenta regra. Só é conferido sobre partes bem formadas.
/// </summary>
public sealed class ConferenciaDoConteudoDoModeloGrafoTests
{
    private static readonly DadosCalculadosDoCatalogo SemCalculados = DadosCalculadosDoCatalogo.Nenhum;

    private static readonly PaginaDoModelo Revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);

    private static ConteudoDoModelo Conteudo(params ItemDoModelo[] itens) => new("Habilitação", [Pagina(), Revisao], itens, [], [], []);

    private static List<FieldError> Conferir(
        ConteudoDoModelo conteudo,
        DeclaracaoDoFormulario? declaracao = null,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>>? derivacoes = null) =>
        ConferenciaDoConteudoDoModelo.Conferir(declaracao ?? DeOutraFaseObrigatoria, conteudo, derivacoes is null ? SemCalculados : DadosCalculadosDoCatalogo.De(derivacoes.Select(static d => new DadoCalculadoDoCatalogo(d.Key, d.Key, "INSCRICAO", d.Value))), leitura: LeituraDoConteudoDoModelo.Inteira(conteudo), dadosRecusadosPeloCatalogo: new HashSet<string>(StringComparer.Ordinal));

    private static ItemDoModelo Opcional(string dado, int ordem = 0) => Item(dado, ordem).ComObrigatoriedade(Obrigatoriedade.Nunca);

    [Fact(DisplayName = "A regra do item que cita dado que o modelo não coleta é recusada, sem campo, no caminho do conteúdo")]
    public void Item_CitaDadoDesconhecido_Recusa()
    {
        List<FieldError> erros = Conferir(Conteudo(Item("CERTIFICADO", 0, Quando("CONCLUSAO_REGULAR"))));

        erros.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "conteudo",
            Error = new { Code = GrafoFormularioErrorCodes.CitaDadoNaoConhecido },
        });
    }

    [Fact(DisplayName = "O pressuposto é dado conhecido antes do formulário: a regra que o cita passa")]
    public void Item_CitaPressuposto_Aceita() =>
        Conferir(Conteudo(Item("CERTIFICADO", 0, Quando("CONCLUSAO_REGULAR"))) with { Pressupostos = ["CONCLUSAO_REGULAR"] }).Should().BeEmpty();

    [Fact(DisplayName = "O termo só cita o que o modelo coleta")]
    public void Termo_CitaDadoDesconhecido_Recusa()
    {
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO")) with { Termos = [Termo("LGPD", 0, Quando("OUTRO_DADO"))] };

        Conferir(conteudo).Should().ContainSingle().Which.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "O documento exigido que cita dado que o modelo não coleta é recusado no índice dele, e o que cita o coletado passa")]
    public void Documento_CitaDadoDesconhecido_RecusaNoIndice()
    {
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO")) with
        {
            ConjuntoDeDocumentos = Conjunto(Documento("RG", Quando("CERTIFICADO")), Documento("LAUDO_MEDICO", Quando("OUTRO_DADO"))),
        };

        FieldError recusa = Conferir(conteudo).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("conteudo.conjuntoDeDocumentos.documentosExigidos[1].quando[0][0].dado");
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        recusa.Error.Message.Should().Be("O documento exigido usa um dado que o modelo não coleta, não calcula e não recebe de outro formulário.");
    }

    [Fact(DisplayName = "O documento de um grupo que cita dado que o modelo não coleta é recusado no caminho do grupo, e o que cita o coletado passa")]
    public void DocumentoDeGrupo_CitaDadoDesconhecido_RecusaNoCaminhoDoGrupo()
    {
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO")) with
        {
            ConjuntoDeDocumentos = ConjuntoComGrupos(GrupoDeDocumentos(1, Documento("RG", Quando("CERTIFICADO")), Documento("LAUDO_MEDICO", Quando("OUTRO_DADO")))),
        };

        FieldError recusa = Conferir(conteudo).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("conteudo.conjuntoDeDocumentos.gruposDeDocumentos[0].documentos[1].quando[0][0].dado");
        recusa.Error.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "O documento de um grupo multiplicado por opção de dado que o modelo não coleta é recusado no dado das opções")]
    public void DocumentoDeGrupo_PorOpcaoDeDadoDesconhecido_RecusaNoDadoDasOpcoes()
    {
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO")) with
        {
            ConjuntoDeDocumentos = ConjuntoComGrupos(GrupoDeDocumentos(1, Documento("LAUDO_MEDICO", porOpcao: new("OUTRO_DADO", [])))),
        };

        Conferir(conteudo).Should().ContainSingle().Which.Field.Should().Be("conteudo.conjuntoDeDocumentos.gruposDeDocumentos[0].documentos[0].porOpcao.dadoCodigo");
    }

    [Fact(DisplayName = "A recusa aponta a referência desconhecida entre várias condições")]
    public void Documento_VariasCondicoes_ApontaReferenciaDesconhecida()
    {
        JsonElement valor = JsonSerializer.SerializeToElement(true);
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas(
        [
            (0, CondicaoDnf.Criar("CERTIFICADO", Operador.Igual, valor).Value!),
            (1, CondicaoDnf.Criar("CERTIFICADO", Operador.Igual, valor).Value!),
            (1, CondicaoDnf.Criar("OUTRO_DADO", Operador.Igual, valor).Value!),
        ]).Value!;
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO")) with { ConjuntoDeDocumentos = Conjunto(Documento("RG", condicao)) };

        FieldError recusa = Conferir(conteudo).Should().ContainSingle().Subject;

        recusa.Field.Should().Be("conteudo.conjuntoDeDocumentos.documentosExigidos[0].quando[1][1].dado");
        recusa.Error.Message.Should().NotContain("OUTRO_DADO");
    }

    [Fact(DisplayName = "A citação do termo é recusada antes da do documento exigido: o grafo para na primeira recusa")]
    public void Grafo_ParaNaPrimeiraRecusa()
    {
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO")) with
        {
            Termos = [Termo("LGPD", 0, Quando("OUTRO_DADO"))],
            ConjuntoDeDocumentos = Conjunto(Documento("LAUDO_MEDICO", Quando("OUTRO_DADO"))),
        };

        Conferir(conteudo).Should().ContainSingle().Which.Error.Message.Should().NotContain("documento exigido");
    }

    [Fact(DisplayName = "O grafo só é conferido depois da estrutura: com o item fora de seção, a citação desconhecida não é lida")]
    public void Grafo_NaoEConferidoComEstruturaRecusada()
    {
        ConteudoDoModelo conteudo = Conteudo(Item("CERTIFICADO", 0, Quando("OUTRO_DADO")) with { PaginaCodigo = null });

        Conferir(conteudo).Should().ContainSingle().Which.Error.Code.Should().Be(EstruturaFormularioErrorCodes.ItemForaDeSecao);
    }

    [Fact(DisplayName = "O campo opcional que alimenta a negação de uma regra é recusado; obrigatório passa")]
    public void CampoOpcional_AlimentaNegacao_Recusa()
    {
        ItemDoModelo cota = Item("COTA", 1, Quando("DECLARA_IRPF_MEMBRO_FAMILIA", Operador.Diferente));

        Conferir(Conteudo(Opcional("DECLARA_IRPF_MEMBRO_FAMILIA"), cota)).Should().ContainSingle()
            .Which.Error.Code.Should().Be(ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
        Conferir(Conteudo(Item("DECLARA_IRPF_MEMBRO_FAMILIA"), cota)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O campo opcional que alimenta derivado citado, direta ou por outro derivado, é recusado")]
    public void CampoOpcional_AlimentaDerivadoCitadoTransitivamente_Recusa()
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal)
        {
            ["EGRESSO_ESCOLA_PUBLICA"] = ["TIPO_ESCOLA"],
            ["COTA_DERIVADA"] = ["EGRESSO_ESCOLA_PUBLICA"],
        };

        List<FieldError> erros = Conferir(
            Conteudo(Opcional("TIPO_ESCOLA"), Item("COTA", 1, Quando("COTA_DERIVADA"))), DaInscricao, derivacoes);

        erros.Should().ContainSingle().Which.Error.Code.Should().Be(ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
    }

    [Fact(DisplayName = "O campo opcional que só alimenta derivado que nenhuma regra cita não é recusado")]
    public void CampoOpcional_AlimentaDerivadoNaoCitado_Aceita()
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal) { ["OUTRO_DERIVADO"] = ["RENDA_DECLARADA"] };

        Conferir(Conteudo(Opcional("RENDA_DECLARADA"), Item("COTA", 1)), DaInscricao, derivacoes).Should().BeEmpty();
    }

    [Theory(DisplayName = "Derivados que se citam em cadeia e em diamante chegam à mesma base: opcional é recusado uma vez, obrigatório passa")]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void CampoOpcional_AlimentaDerivadosEmCadeiaEDiamante(bool baseOpcional, int recusas)
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal)
        {
            ["DERIVADO_1"] = ["DERIVADO_2", "DERIVADO_3"],
            ["DERIVADO_2"] = ["DERIVADO_3"],
            ["DERIVADO_3"] = ["BASE"],
        };
        ItemDoModelo @base = baseOpcional ? Opcional("BASE") : Item("BASE");

        List<FieldError> erros = Conferir(Conteudo(@base, Item("COTA", 1, Quando("DERIVADO_1"))), DaInscricao, derivacoes);

        erros.Select(static e => e.Error.Code).Should().HaveCount(recusas).And.AllBe(ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
    }

    [Fact(DisplayName = "Dado que se deriva de um derivado que depende dele de volta é expandido uma vez só, e a base opcional continua recusada")]
    public void CampoOpcional_AlimentaDerivadosQueSeCitamDeVolta_RecusaSemLacoInfinito()
    {
        Dictionary<string, IReadOnlyCollection<string>> derivacoes = new(StringComparer.Ordinal)
        {
            ["CICLO_A"] = ["CICLO_B"],
            ["CICLO_B"] = ["CICLO_A", "BASE"],
        };

        List<FieldError> erros = Conferir(
            Conteudo(Item("CICLO_A"), Opcional("BASE", 1), Item("COTA", 2, Quando("CICLO_A"))), DaInscricao, derivacoes);

        FieldError recusa = erros.Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
        recusa.Error.Message.Should().Contain("'BASE'");
    }
}
