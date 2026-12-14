namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.CenarioDeRetificacaoDeTeste;

/// <summary>
/// Na retificação, a condição de aplicação de uma exigência só cita, de outro formulário, dado que o formulário
/// dele coletou em todas as versões publicadas; o dado do próprio formulário segue a versão dele (UNI-REQ-0144).
/// </summary>
public sealed class RetificacaoGatilhosDasExigenciasTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private const string DadoAusente = "Retificacao.DadoAusenteDeVersaoPublicada";

    private static IReadOnlyList<FieldError> Recusas(
        ProcessoSeletivo processo, DadosDasVersoesPublicadas? publicadas, FaseCronograma fase, PapelDoFormularioDeTeste papel, string dado,
        CatalogoDosDadosCitados? catalogo = null)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(processo.Declaracao(), catalogo ?? CadastrosDeTeste.SemDadosNoCatalogo) with { Publicadas = HistoricoDasVersoesPublicadas.Lido(publicadas) };

        return ConferenciaDosGatilhosDasExigencias.Conferir(conhecimento, [new GatilhoDaExigencia(0, FormularioDeTeste.CodigoDoPapel(papel), fase.Id, [Condicao(dado)])], NenhumDado);
    }

    private static CondicaoGatilho Condicao(string dado) =>
        CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;

    [Fact(DisplayName = "O gatilho que cita dado de outro formulário devolve a falha de leitura do histórico")]
    public void Conferir_GatilhoDeOutroFormularioComHistoricoIlegivel_DevolveFalhaDaLeitura()
    {
        Cenario cenario = Publicado();
        DomainError falha = new("Teste.HistoricoIlegivel", "Não foi possível ler o histórico de teste.");
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(cenario.Processo.Declaracao(), CadastrosDeTeste.SemDadosNoCatalogo)
            with
        { Publicadas = HistoricoDasVersoesPublicadas.Ilegivel(falha) };
        GatilhoDaExigencia gatilho = new(0, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao), cenario.Habilitacao.Id, [Condicao(Novo)]);

        FieldError recusa = ConferenciaDosGatilhosDasExigencias.Conferir(conhecimento, [gatilho], NenhumDado).Should().ContainSingle().Which;
        recusa.Error.Code.Should().Be(falha.Code);
        recusa.Error.Message.Should().Be(falha.Message);
    }

    [Fact(DisplayName = "A exigência da habilitação não cita dado que só a base da inscrição coleta; a da inscrição, cita")]
    public void Exigencia_GatilhoEmDadoNaoGarantido_SoNaFaseDoProprioFormulario()
    {
        Cenario cenario = Publicado();
        ProcessoSeletivo processo = cenario.Processo;

        Recusas(processo, cenario.Publicadas, cenario.Habilitacao, PapelDoFormularioDeTeste.Habilitacao, Novo)
            .Should().ContainSingle().Which.Error.Code.Should().Be(DadoAusente);
        Recusas(processo, cenario.Publicadas, cenario.Inscricao, PapelDoFormularioDeTeste.Inscricao, Novo)
            .Should().BeEmpty("as exigências da inscrição seguem a versão do próprio formulário");
        Recusas(processo, publicadas: null, cenario.Habilitacao, PapelDoFormularioDeTeste.Habilitacao, Novo)
            .Should().BeEmpty("sem versão publicada, ninguém preencheu versão anterior");
    }

    /// <summary>
    /// Com a inscrição, obrigatória, e o pedido de isenção, facultativo, na mesma fase, a exigência diz a que formulário
    /// pertence: o dado novo do próprio formulário segue a versão dele, e o da inscrição, que o pedido de isenção alcança,
    /// precisa estar em todas as versões publicadas.
    /// </summary>
    [Theory(DisplayName = "Com dois formulários na fase da exigência, só o dado do outro formulário precisa estar em todas as versões")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, Novo, true)]
    [InlineData(PapelDoFormularioDeTeste.IsencaoTaxa, "LAUDO", true)]
    [InlineData(PapelDoFormularioDeTeste.IsencaoTaxa, Novo, false)]
    public void Exigencia_FaseComDoisFormularios_SegueOProprioFormulario(PapelDoFormularioDeTeste papel, string dado, bool aceito)
    {
        FaseCronograma unica = Fase(1, "INSCRICAO", coletaInscricao: true, coletaIsencao: true);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: unica);
        DadosDasVersoesPublicadas publicadas = PublicarFormulariosNaMesmaFase(processo, unica);

        IReadOnlyList<FieldError> recusas = Recusas(processo, publicadas, unica, papel, dado);

        (recusas.Count == 0).Should().Be(aceito);
        recusas.Should().OnlyContain(recusa => recusa.Error.Code == DadoAusente);
    }

    [Fact(DisplayName = "A exigência da inscrição não cita dado do pedido de isenção da mesma fase, que é facultativo")]
    public void Exigencia_DadoDoFormularioFacultativoDaMesmaFase_NaoEAlcancado()
    {
        FaseCronograma unica = Fase(1, "INSCRICAO", coletaInscricao: true, coletaIsencao: true);
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: unica);
        DadosDasVersoesPublicadas publicadas = PublicarFormulariosNaMesmaFase(processo, unica);

        Recusas(processo, publicadas, unica, PapelDoFormularioDeTeste.Inscricao, "LAUDO")
            .Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado);
    }

    [Fact(DisplayName = "O gatilho da exigência da habilitação no derivado que a regra alterada faz depender de dado não garantido é recusado")]
    public void Exigencia_DerivadoPassaADependerDeDadoNaoGarantido_Recusa()
    {
        Cenario cenario = Publicado();
        ProcessoSeletivo processo = cenario.Processo;
        processo.DefinirRegrasDerivacao(Derivacoes(indireto: false, "TEM_RENDA")).IsSuccess.Should().BeTrue();
        Recusas(processo, cenario.Publicadas, cenario.Habilitacao, PapelDoFormularioDeTeste.Habilitacao, "RENDA_DECLARADA").Should().BeEmpty();

        processo.DefinirRegrasDerivacao(Derivacoes(indireto: false, Novo)).IsSuccess.Should().BeTrue();

        Recusas(processo, cenario.Publicadas, cenario.Habilitacao, PapelDoFormularioDeTeste.Habilitacao, "RENDA_DECLARADA")
            .Should().ContainSingle().Which.Error.Code.Should().Be(DadoAusente);
    }

    [Fact(DisplayName = "O agregado cujo dado de membro só a base da inscrição coleta é recusado na exigência da habilitação")]
    public void Exigencia_AgregadoComDadoDeMembroNaoGarantido_Recusa()
    {
        Cenario cenario = Publicado();
        CatalogoDosDadosCitados catalogo = CadastrosDeTeste.SemDadosNoCatalogo with
        {
            DependenciasDosDerivados = new Dictionary<string, IReadOnlyCollection<string>> { ["TOTAL_DO_NOVO"] = [Novo] },
        };

        Recusas(cenario.Processo, cenario.Publicadas, cenario.Habilitacao, PapelDoFormularioDeTeste.Habilitacao, "TOTAL_DO_NOVO", catalogo)
            .Should().ContainSingle().Which.Error.Code.Should().Be(DadoAusente);
    }

    [Fact(DisplayName = "O dado conhecido só em fase posterior recebe só a recusa da fase, sem a das versões publicadas")]
    public void Exigencia_DadoComRecusaDeFase_NaoRecebeAindaAGarantia()
    {
        Cenario cenario = Publicado();
        CatalogoDosDadosCitados catalogo = CadastrosDeTeste.SemDadosNoCatalogo with
        {
            FaseDoCatalogoPorDado = new Dictionary<string, string> { [Novo] = "MATRICULA" },
        };

        Recusas(cenario.Processo, cenario.Publicadas, cenario.Habilitacao, PapelDoFormularioDeTeste.Habilitacao, Novo, catalogo)
            .Should().ContainSingle().Which.Error.Code.Should().Be(ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior);
    }
}
