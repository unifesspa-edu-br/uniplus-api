namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.CenarioDeRetificacaoDeTeste;

/// <summary>
/// Ao congelar a retificação, o formulário e as exigências de um formulário só usam, de outro formulário, fato
/// que o formulário dela coletou em todas as versões publicadas, e a inscrição não deixa de coletar o
/// que já coletava (UNI-REQ-0144): o candidato pode ter preenchido cada formulário em qualquer versão.
/// </summary>
/// <remarks>
/// O cenário publica duas versões: a inscrição coleta <c>TEM_RENDA</c> e o grupo <c>FAMILIA</c> nas
/// duas, e <see cref="Novo"/> só na segunda, que é a base da retificação; a habilitação, quando existe,
/// coleta <c>COMPROVANTE</c> nas duas. As escritas valem em rascunho; a recusa é a da conferência do congelamento.
/// </remarks>
public sealed class RetificacaoFatosDasVersoesPublicadasTests
{
    private const string FatoAusente = "Retificacao.FatoAusenteDeVersaoPublicada";

    // ══════════════════════════════════════════════════════════════════════════════
    // CA-01 — a inscrição continua coletando o que já coletava, no mesmo papel
    // ══════════════════════════════════════════════════════════════════════════════

    [Theory(DisplayName = "O congelamento recusa a inscrição que deixa de coletar, no mesmo papel, fato que a versão base coletava")]
    [InlineData("item retirado")]
    [InlineData("item se torna campo de grupo")]
    [InlineData("grupo retirado")]
    public void Inscricao_DeixaDeColetarFatoDaBase_Recusa(string caso)
    {
        Cenario cenario = Publicado();
        ProcessoSeletivo processo = cenario.Processo;

        Result escrita = caso switch
        {
            "item retirado" => processo.DefinirItens([Item(Novo, 1)]),
            "item se torna campo de grupo" => processo.DefinirItens([Item(Novo, 1)], grupos: [Familia(2, "MEMBRO_RENDA", "TEM_RENDA")]),
            _ => processo.DefinirItens([Item("TEM_RENDA", 0), Item(Novo, 1)], grupos: []),
        };

        escrita.IsSuccess.Should().BeTrue(escrita.Error?.Message, "a escrita só atinge o rascunho");
        cenario.PrimeiraCausa()!.Code.Should().Be("Retificacao.FatoJaColetadoRemovido");
    }

    [Fact(DisplayName = "O congelamento aceita item acrescentado antes dos que a inscrição já coletava, deslocando a ordem deles")]
    public void Inscricao_ItemNovoAntesDosDaBase_Aceita()
    {
        Cenario cenario = Publicado();

        Result escrita = cenario.Processo.DefinirItens(
            [Item("ANTES", 0), Item("TEM_RENDA", 1), Item(Novo, 2)], grupos: [Familia(3, "MEMBRO_RENDA")]);

        escrita.IsSuccess.Should().BeTrue(escrita.Error?.Message);
        cenario.PrimeiraCausa().Should().BeNull();
    }

    [Fact(DisplayName = "Sem versão publicada, a inscrição não tem fato já coletado a preservar")]
    public void SemVersaoPublicada_NaoHaOQueConferir()
    {
        Cenario cenario = Publicado();
        cenario.Processo.DefinirItens([Item(Novo, 1)]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(cenario.Processo).Should().BeNull();
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CA-02 — formulário e exigência de outro formulário
    // ══════════════════════════════════════════════════════════════════════════════

    [Fact(DisplayName = "Item da habilitação cita fato da inscrição coletado em todas as versões; o que só a base coleta é recusado")]
    public void Habilitacao_ItemCitaFatoDaInscricao_SoOGarantido()
    {
        Cenario cenario = Publicado();
        ProcessoSeletivo processo = cenario.Processo;

        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE", 0, "TEM_RENDA")])
            .IsSuccess.Should().BeTrue();
        cenario.PrimeiraCausa().Should().BeNull();

        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE", 0, Novo)])
            .IsSuccess.Should().BeTrue();
        cenario.PrimeiraCausa()!.Code.Should().Be(FatoAusente);
    }

    [Theory(DisplayName = "Exibição de seção, condição de termo e exibição de grupo da habilitação não citam fato que só a base da inscrição coleta")]
    [InlineData("secao")]
    [InlineData("termo")]
    [InlineData("grupo")]
    public void Habilitacao_DemaisRegrasCitamFatoNaoGarantido_Recusa(string regra)
    {
        Cenario cenario = Publicado();

        Result escrita = EscreverRegraQueCitaFatoNovo(cenario, regra);

        escrita.IsSuccess.Should().BeTrue(escrita.Error?.Message);
        cenario.PrimeiraCausa()!.Code.Should().Be(FatoAusente);
    }

    private static Result EscreverRegraQueCitaFatoNovo(Cenario cenario, string regra) => regra switch
    {
        "secao" => cenario.Processo.DefinirFormulario(
            PapelDoFormularioDeTeste.Habilitacao, cenario.Habilitacao.Id, null, PaginasDaHabilitacao(exibicaoDaSegunda: Novo)),
        "termo" => cenario.Processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita(Novo)]),
        _ => cenario.Processo.DefinirFatosColetados(
            PapelDoFormularioDeTeste.Habilitacao, [Item("COMPROVANTE", 0)],
            [GrupoColetadoDeTeste.Agrupando("DEPENDENTES", 1)
                .ComRotulo("Dependentes")
                .ExibidoQuando(Cita(Novo))
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .ComCampos(Campo("DEPENDENTE_RENDA", 0))
                .Construir()]),
    };

    [Fact(DisplayName = "O formulário de habilitação acrescentado depois da publicação também não cita fato que só a base da inscrição coleta")]
    public void HabilitacaoAcrescentadaNaRetificacao_CitaFatoNaoGarantido_Recusa()
    {
        Cenario cenario = Publicado(comHabilitacao: false);
        ProcessoSeletivo processo = cenario.Processo;
        processo.DefinirFormulario(
                PapelDoFormularioDeTeste.Habilitacao, cenario.Habilitacao.Id, null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao))
            .IsSuccess.Should().BeTrue();

        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE", 0, Novo)])
            .IsSuccess.Should().BeTrue();

        cenario.PrimeiraCausa()!.Code.Should().Be(FatoAusente);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CA-03 — regra de derivação alterada, conferida no congelamento sobre as derivações do documento
    // ══════════════════════════════════════════════════════════════════════════════

    [Theory(DisplayName = "O congelamento recusa o derivado citado pela habilitação que a regra alterada faz depender de fato que só a base da inscrição coleta")]
    [InlineData(false)]
    [InlineData(true)]
    public void Congelamento_DerivadoCitadoPassaADependerDeFatoNaoGarantido_Recusa(bool indireto)
    {
        Cenario cenario = Publicado();
        ProcessoSeletivo processo = cenario.Processo;
        processo.DefinirRegrasDerivacao(Derivacoes(indireto, "TEM_RENDA")).IsSuccess.Should().BeTrue();
        processo.DefinirFatosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE", 0, "RENDA_DECLARADA")])
            .IsSuccess.Should().BeTrue();
        ItemDoChecklist(cenario).Ok.Should().BeTrue();

        processo.DefinirRegrasDerivacao(Derivacoes(indireto, Novo)).IsSuccess.Should().BeTrue("a escrita da derivação não confere as citações");

        cenario.PrimeiraCausa()!.Code.Should().Be(FatoAusente);
        ItemDoChecklist(cenario).Ok.Should().BeFalse();
    }

    [Fact(DisplayName = "O derivado usado só pela inscrição depende de fato novo da inscrição sem recusa no congelamento")]
    public void Congelamento_DerivadoUsadoSoPelaInscricao_Aceita()
    {
        Cenario cenario = Publicado();
        cenario.Processo.DefinirRegrasDerivacao(Derivacoes(indireto: false, Novo)).IsSuccess.Should().BeTrue();

        Result itens = cenario.Processo.DefinirItens([Item("TEM_RENDA", 0), Item(Novo, 1), ItemQueCita("USA_RENDA", 3, "RENDA_DECLARADA")]);

        itens.IsSuccess.Should().BeTrue(itens.Error?.Message);
        ItemDoChecklist(cenario).Ok.Should().BeTrue("a inscrição segue a versão do próprio formulário");
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // Cenário
    // ══════════════════════════════════════════════════════════════════════════════

    private static ItemConformidade ItemDoChecklist(Cenario cenario) =>
        ChecklistDeConformidade.AvaliarConformidade(cenario.Processo.Declaracao(), cenario.Cadastros)
            .Single(static i => i.Codigo == "formulario_regra_cita_dado_conhecido");

    private static TermoExigidoFormulario TermoQueCita(string fato) =>
        TermoExigidoFormulario.Criar(
            "TERMO_0", 0,
            new VersaoTermoEscolhida(Guid.CreateVersion7(), Guid.CreateVersion7(), "TERMO_DE_TESTE", 1, "Declaração", "Texto", "Base legal", FormaAceite.RegistroSemEnderecoIp, new string('a', 64)),
            Cita(fato), Obrigatoriedade.Sempre).Value!;

    /// <summary>As páginas mínimas da habilitação com uma segunda seção, que a exibição dada condiciona.</summary>
    private static IReadOnlyList<PaginaDoFormulario> PaginasDaHabilitacao(string exibicaoDaSegunda) =>
    [
        PaginaDoFormulario.Criar(new PaginaEstrutura(FormularioDeTeste.Secao, 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
        PaginaDoFormulario.Criar(new PaginaEstrutura("RENDA", 1, TipoPaginaFormulario.Secao, null), "Renda", null, null, Cita(exibicaoDaSegunda)).Value!,
        PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
    ];
}
