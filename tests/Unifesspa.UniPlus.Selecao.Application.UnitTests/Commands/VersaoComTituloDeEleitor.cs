namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A versão da chamada no formato do PSR 2027: a inscrição pergunta a nacionalidade e o nascimento, e é dela a idade na data do
/// envio; a habilitação, em fase posterior, pergunta a família e pede o título de eleitor da candidata, conforme a idade, e o de
/// cada membro da família, conforme a maioridade.
/// </summary>
internal sealed class VersaoComTituloDeEleitor
{
    internal const string Nacionalidade = "NACIONALIDADE";
    internal const string Nascimento = "DATA_NASCIMENTO";
    internal const string Idade = DerivadosDoSistemaInscricao.IdadeNaDataDoEnvio;
    internal const string Familia = "GRUPO_COMPOSICAO_FAMILIAR";
    private const string Parentesco = CandidatoComoMembro.DadoParentesco;

    /// <summary>O dia em que se conta a maioridade de quem é da família, depois do envio do formulário.</summary>
    internal static readonly DateOnly DiaDaMaioridade = new(2027, 1, 29);

    private readonly RestricaoValor[] _limitesDoNascimento;

    private static readonly string[] BaixaRenda = ["LB_EP", "LB_PCD", "LB_PPI", "LB_Q"];

    /// <param name="limitesDoNascimento">O que se aceita no nascimento de quem é da família; sem nada, qualquer data.</param>
    internal VersaoComTituloDeEleitor(params RestricaoValor[] limitesDoNascimento) : this(Idade, limitesDoNascimento)
    {
    }

    /// <param name="idade">A idade que decide se a candidata deve o título de eleitor.</param>
    /// <param name="limitesDoNascimento">O que se aceita no nascimento de quem é da família; sem nada, qualquer data.</param>
    internal VersaoComTituloDeEleitor(string idade, params RestricaoValor[] limitesDoNascimento)
    {
        _limitesDoNascimento = limitesDoNascimento;
        EnvelopeReidratado simples = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new FormularioDaInscricaoDeTeste(FormularioDeTeste.CodigoDaInscricao, Obrigatorio: true, [Nacionalidade], []));
        FaseCronograma[] fases = [.. simples.Configuracao.Cronograma.CronogramaFases, FaseDaHabilitacao()];
        FormularioProcesso habilitacao = FormularioProcesso.Criar(
            new FormularioDeclarado(CodigoDoFormulario.Criar(CenarioDoRascunhoDaConvocacao.Formulario).Value!, fases[^1].Id, true),
            CronogramaDoProcesso.Do(fases), null, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Value!;
        DaCandidata = Exigencia(habilitacao, "TITULO_ELEITOR", Condicao(Nacionalidade, Operador.Diferente, "ESTRANGEIRO"), Condicao(idade, Operador.MaiorIgual, 18));
        DoMembro = Exigencia(habilitacao, "TITULO_ELEITOR_DO_MEMBRO",
            Condicao(ModalidadeDoCandidato.DadoDaConvocacao, Operador.AlgumDe, BaixaRenda),
            Condicao(IdadeDoMembro.Maioridade, Operador.Igual, true),
            Condicao(Parentesco, Operador.Diferente, CandidatoComoMembro.ProprioCandidato));
        Lida = new EnvelopeReidratado(Configuracao(simples.Configuracao, fases, habilitacao), simples.Dados, simples.HashDocumento, simples.FusoHorario,
            retificacao: null, conformidade: null, simples.DadosDeCatalogo);
    }

    internal EnvelopeReidratado Lida { get; }

    internal DocumentoExigido DaCandidata { get; }

    internal DocumentoExigido DoMembro { get; }

    private ConfiguracaoPublicada Configuracao(ConfiguracaoPublicada simples, FaseCronograma[] fases, FormularioProcesso habilitacao)
    {
        FormularioProcesso inscricao = simples.Coleta.Formularios[0];
        GrupoColetado familia = GrupoDaFamilia(habilitacao);
        DadoColetado nascimento = Campo(Nascimento, 1, TipoDeCampo.Data).NaSecao(FormularioDeTeste.Secao).NoFormulario(inscricao).Construir();
        ColetaDeclarada coleta = new(ConfiguracaoPublicadaDeTeste.CamposDaColeta([.. simples.Coleta.Itens, nascimento], [familia]), [familia],
            [habilitacao, inscricao], [], [], [], null);
        return new ConfiguracaoPublicada(new CronogramaDeclarado(simples.Cronograma.Localidade, null, fases), simples.Avaliacao, simples.Vagas,
            Exigencias(), coleta, simples.DivulgacaoETaxa, null)
        {
            DatasDeReferenciaDosDados = [new(IdadeDoMembro.Maioridade, DiaDaMaioridade, null)],
            DonosDosDadosCalculados = [new(Idade, inscricao.Codigo.Valor)],
        };
    }

    private ExigenciasDeclaradas Exigencias() => new([DaCandidata, DoMembro],
    [
        RegraDeComprovacao.CriarRegraDeDocumento(DaCandidata, 0).Value!,
        RegraDeComprovacao.CriarRegraDeDocumento(DoMembro, 1, grupoDoFormularioParaRepeticao: Familia).Value!,
    ]);

    private GrupoColetado GrupoDaFamilia(FormularioProcesso habilitacao) => GrupoColetadoDeTeste.Agrupando(Familia, 0)
        .NaSecao(FormularioDeTeste.Secao).ComOcorrencias(1, null).IncluindoOCandidato().ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ComCampos(
            Campo(IdadeDoMembro.Nascimento, 0, TipoDeCampo.Data).ComRestricoes(_limitesDoNascimento).Construir(),
            Campo(Parentesco, 1, TipoDeCampo.Texto).ComFormato("LIVRE").Construir())
        .NoFormulario(habilitacao).Construir();

    private static DadoColetadoDeTeste Campo(string dado, int ordem, TipoDeCampo tipo) =>
        DadoColetadoDeTeste.Coletando(dado, ordem).ComRotulo("Pergunta do PSR").DoTipo(tipo).ComObrigatoriedade(Obrigatoriedade.Sempre);

    private static FaseCronograma FaseDaHabilitacao() => FaseCronograma.Criar(ChaveLocal.Criar("fase_habilitacao").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "HABILITACAO", OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], RegraRecurso: null), bancasRequeridas: []).Value!;

    private static DocumentoExigido Exigencia(FormularioProcesso formulario, string tipo, params CondicaoGatilho[] condicoes) =>
        DocumentoExigidoDeTeste.Novo().NaFase(formulario.FaseId!.Value).NoFormulario(formulario.Codigo).ComTipo(tipo, tipo, "PESSOAL")
            .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!).Condicional(condicoes).Criar().Value!;

    private static CondicaoGatilho Condicao(string dado, Operador operador, object valor) =>
        CondicaoGatilho.Criar(0, dado, operador, JsonSerializer.SerializeToElement(valor)).Value!;
}
