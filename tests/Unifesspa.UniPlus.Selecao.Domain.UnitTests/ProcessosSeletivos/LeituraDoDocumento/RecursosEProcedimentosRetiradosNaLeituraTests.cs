namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>
/// O recurso e o procedimento de recurso que a leitura do documento retira por um dado recusado continuam conferidos pelos dados
/// aceitos, no assunto da regra que não lê o dado recusado, uma vez só, sobre a lista como o autor a escreveu.
/// </summary>
public sealed class RecursosEProcedimentosRetiradosNaLeituraTests
{
    private const string PrazoNaoPositivo = "RecursoDaEtapa.PrazoNaoPositivo";
    private const string Duplicado = "EtapaProcesso.RecursoDuplicadoNaEtapa";
    private const string ForaDosPreliminares = "EtapaProcesso.AncoraNaoEhProdutoPreliminarDaEtapa";

    private static readonly CodigosDoProcedimentoDeRecurso DaEtapa = CodigosDoProcedimentoDeRecurso.DaEtapa;
    private static readonly CodigosDoProcedimentoDeRecurso DaFase = CodigosDoProcedimentoDeRecurso.DaFase;

    [Fact(DisplayName = "O recurso retirado pelo prazo não esconde a disputa dos outros pelo mesmo resultado preliminar")]
    public void RecursoRetirado_DisputaPeloMesmoPreliminar_Recusada() =>
        CausasDosRecursos(RecursoSemPrazo(), Recurso(1)).Should().Equal(
            ("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo), ("/etapas/0/recursos", Duplicado));

    [Fact(DisplayName = "O recurso retirado pelo prazo, com publicação de referência fora dos preliminares, também tem essa publicação recusada")]
    public void RecursoRetirado_ForaDosPreliminares_Recusado() =>
        CausasDosRecursos(RecursoSemPrazo("ATO-FORA"), Recurso(1)).Should().Equal(
            ("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo), ("/etapas/0/recursos", ForaDosPreliminares));

    [Fact(DisplayName = "Com produto recusado, a publicação fora dos preliminares não é julgada, e a disputa pelo mesmo preliminar continua")]
    public void ProdutoRecusado_SoADisputaContinua()
    {
        EtapaNoDocumento foraDosPreliminares = EtapaComProdutoRecusado(RecursoSemPrazo("ATO-FORA"), Recurso(1));
        EtapaNoDocumento disputa = EtapaComProdutoRecusado(RecursoSemPrazo(), Recurso(1));

        CausasNaEtapa(foraDosPreliminares).Should().Equal(("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo));
        CausasNaEtapa(disputa).Should().Equal(("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo), ("/etapas/0/recursos", Duplicado));
        CausasNaEtapa(disputa, PublicacoesDaEtapa).Should().Equal(("/etapas/0/publicacoesPrevistas/1/atoCodigo", EtapaProcessoErrorCodes.AtoDoProdutoNaoEncontrado),
            ("/etapas/0/publicacoesPrevistas/0/atoCodigo", "ProcessoSeletivo.TipoDeAtoSemVersaoVigente"));
        CausasNaEtapa(foraDosPreliminares, PublicacoesDaEtapa).Should().Equal(("/etapas/0/publicacoesPrevistas/1/atoCodigo", EtapaProcessoErrorCodes.AtoDoProdutoNaoEncontrado),
            ("/etapas/0/publicacoesPrevistas/0/atoCodigo", "ProcessoSeletivo.TipoDeAtoSemVersaoVigente"));
    }

    [Fact(DisplayName = "A disputa pelo mesmo preliminar sai uma vez só, com recurso retirado ou com procedimento retirado")]
    public void Disputa_SaiUmaVezSo()
    {
        ProcedimentoNoDocumento semTipo = Procedimento(0, TipoMotivoDeDecisao.Classificacao) with { TipoDeDecisao = null };

        CausasDosRecursos(RecursoSemPrazo(), Recurso(1), Recurso(2)).Should().Equal(
            ("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo), ("/etapas/0/recursos", Duplicado));
        CausasNaEtapa(EtapaComRecursos(Recurso(0, AtoDoResultado, semTipo), Recurso(1))).Should().Equal(
            ("/etapas/0/recursos/0/procedimentosDeRecurso/0/tipoDeDecisao", TipoDoMotivoInformado.TipoForaDoVocabulario().Code),
            ("/etapas/0/recursos", Duplicado));
    }

    [Fact(DisplayName = "O procedimento da fase retirado pela regra continua conferido pelo tipo e pela matéria, sem recusa de ausência")]
    public void ProcedimentoDaFaseRetirado_ConferidoPelosDadosAceitos()
    {
        FaseNoDocumento fase = FaseComRegra(Ancorada(),
            ForaDoCatalogo(Procedimento(0, TipoMotivoDeDecisao.AnaliseDocumental)),
            ForaDoCatalogo(Procedimento(1, TipoMotivoDeDecisao.Classificacao)),
            Procedimento(2, TipoMotivoDeDecisao.Classificacao));

        CausasDaFase(fase).Should().Equal(
            ($"{ProcedimentosDaFase}/0/regra/codigo", DaFase.Desconhecido),
            ($"{ProcedimentosDaFase}/1/regra/codigo", DaFase.Desconhecido),
            ($"{ProcedimentosDaFase}/0/tipoDeDecisao", DaFase.ParaDecisaoNaoDeclarada),
            ($"{ProcedimentosDaFase}/2", DaFase.Duplicado));
    }

    [Fact(DisplayName = "Com a regra de recurso da fase recusada, o procedimento continua conferido pelo tipo, e a fase sem procedimento para o tipo dela é recusada")]
    public void RegraDaFaseRecusada_ProcedimentoConferido()
    {
        FaseNoDocumento fase = FaseComRegra(new("REGRA-DIGITADA", "v1"), Procedimento(0, TipoMotivoDeDecisao.AnaliseDocumental));

        CausasDaFase(fase).Should().Equal(
            ("/cronograma/fases/0/regraRecurso/regraCodigo", FaseCronogramaErrorCodes.RegraDeRecursoInvalida),
            ($"{ProcedimentosDaFase}/0/tipoDeDecisao", DaFase.ParaDecisaoNaoDeclarada),
            (RegraDeRecursoDaFase, DaFase.Ausente));
    }

    [Fact(DisplayName = "Os procedimentos do recurso retirado e do que perdeu procedimento continuam conferidos, sem ausência, e o painel fica pendente")]
    public void ProcedimentosDaEtapaRetirados_ConferidosPelosDadosAceitos()
    {
        EtapaNoDocumento etapa = EtapaQueClassifica(
            RecursoSemPrazo(AtoDoResultado,
                Procedimento(0, TipoMotivoDeDecisao.AnaliseDocumental), Procedimento(1, TipoMotivoDeDecisao.Classificacao, "inexistente")),
            Recurso(1, AtoDoDefinitivo,
                Procedimento(0, TipoMotivoDeDecisao.Classificacao), ForaDoCatalogo(Procedimento(1, TipoMotivoDeDecisao.Classificacao))));

        CausasNaEtapa(etapa).Should().Equal(
            ("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo),
            ("/etapas/0/recursos/0/procedimentosDeRecurso/1/alvo/itemChave", ChaveCitadaInexistente.DoItemDeAvaliacao().Code),
            ("/etapas/0/recursos/1/procedimentosDeRecurso/1/regra/codigo", DaEtapa.Desconhecido),
            ("/etapas/0/recursos/0/procedimentosDeRecurso/0/tipoDeDecisao", DaEtapa.ParaDecisaoNaoDeclarada),
            ("/etapas/0/recursos/1/procedimentosDeRecurso/1", DaEtapa.Duplicado));
        ItemDoProcedimentoNoPainel(etapa).Should().BeFalse();
    }

    [Fact(DisplayName = "Com a ordem do documento diferente da ordem padrão, o procedimento repetido é recusado uma vez, na posição do documento")]
    public void OrdemDoDocumentoDiferenteDaPadrao_DuplicadoNaPosicaoDoDocumento()
    {
        FaseNoDocumento fase = FaseComRegra(Ancorada(),
            Procedimento(0, TipoMotivoDeDecisao.Classificacao),
            Procedimento(1, TipoMotivoDeDecisao.Classificacao),
            Procedimento(2, TipoMotivoDeDecisao.AnaliseDocumental));
        CausasDaFase(FaseQueClassificaEAnalisa(fase)).Should().Equal(($"{ProcedimentosDaFase}/1", DaFase.Duplicado));
    }

    [Fact(DisplayName = "A recusa da lista inteira dos recursos não esconde a falta de procedimento do recurso válido nem a do recurso retirado pelo prazo")]
    public void RecusaDaListaInteira_NaoEscondeAusenciaDoPrimeiroRecurso()
    {
        EtapaNoDocumento etapa = EtapaQueClassificaEAnalisa(
            Recurso(0, AtoDoResultado, Procedimento(0, TipoMotivoDeDecisao.Classificacao)),
            Recurso(1).ComParametros(ParametrosDoRecursoDeTeste.Declarados(0m) with { FormularioCodigo = FormularioDoRecurso }));

        CausasNaEtapa(etapa).Should().Equal(
            ("/etapas/0/recursos/1/prazoValor", PrazoNaoPositivo),
            ("/etapas/0/recursos", Duplicado),
            ("/etapas/0/recursos", DaEtapa.Ausente),
            ("/etapas/0/recursos", DaEtapa.Ausente),
            ("/etapas/0/recursos", DaEtapa.Ausente));
    }

    [Fact(DisplayName = "Na etapa, saem primeiro as faltas dos procedimentos de todos os recursos e depois a falta de procedimento de cada recurso")]
    public void Etapa_FaltasDeTodosOsRecursosAntesDasAusencias()
    {
        EtapaNoDocumento etapa = EtapaQueClassificaEAnalisa(
            Recurso(0, AtoDoResultado, Procedimento(0, TipoMotivoDeDecisao.Classificacao), Procedimento(1, TipoMotivoDeDecisao.Classificacao)),
            Recurso(1, AtoDoDefinitivo, Procedimento(0, TipoMotivoDeDecisao.Classificacao), Procedimento(1, TipoMotivoDeDecisao.Classificacao)))
            .Publicando(Preliminar(0, AtoDoResultado), Preliminar(1, AtoDoDefinitivo));

        CausasNaEtapa(etapa).Should().Equal(
            ("/etapas/0/recursos/0/procedimentosDeRecurso/1", DaEtapa.Duplicado),
            ("/etapas/0/recursos/1/procedimentosDeRecurso/1", DaEtapa.Duplicado),
            ("/etapas/0/recursos", DaEtapa.Ausente),
            ("/etapas/0/recursos", DaEtapa.Ausente));
    }

    [Fact(DisplayName = "O procedimento com a regra fora do catálogo cobre o tipo dele, e falta só o procedimento do outro tipo da etapa")]
    public void Etapa_RegraDoProcedimentoRecusada_FaltaSoOOutroTipo() =>
        CausasNaEtapa(EtapaQueClassificaEAnalisa(Recurso(0, AtoDoResultado, ForaDoCatalogo(Procedimento(0, TipoMotivoDeDecisao.Classificacao)))))
            .Should().Equal(
                ("/etapas/0/recursos/0/procedimentosDeRecurso/0/regra/codigo", DaEtapa.Desconhecido),
                ("/etapas/0/recursos", DaEtapa.Ausente));

    [Fact(DisplayName = "O procedimento com o tipo de decisão recusado deixa a cobertura sem julgar, sem recusa de ausência")]
    public void Etapa_TipoDoProcedimentoRecusado_SemAusencia() =>
        CausasNaEtapa(EtapaQueClassificaEAnalisa(
                Recurso(0, AtoDoResultado, Procedimento(0, TipoMotivoDeDecisao.Classificacao) with { TipoDeDecisao = null })))
            .Should().Equal(("/etapas/0/recursos/0/procedimentosDeRecurso/0/tipoDeDecisao", TipoDoMotivoInformado.TipoForaDoVocabulario().Code));

    [Fact(DisplayName = "O procedimento com o alvo recusado cobre o tipo dele, e falta só o procedimento do outro tipo da etapa")]
    public void Etapa_AlvoDoProcedimentoRecusado_FaltaSoOOutroTipo() =>
        CausasNaEtapa(EtapaQueClassificaEAnalisa(
                Recurso(0, AtoDoResultado, Procedimento(0, TipoMotivoDeDecisao.Classificacao, "inexistente"))))
            .Should().Equal(
                ("/etapas/0/recursos/0/procedimentosDeRecurso/0/alvo/itemChave", ChaveCitadaInexistente.DoItemDeAvaliacao().Code),
                ("/etapas/0/recursos", DaEtapa.Ausente));

    [Fact(DisplayName = "O recurso retirado pelo prazo tem os procedimentos conferidos, e falta o procedimento do outro tipo da etapa")]
    public void Etapa_RecursoRetiradoPeloPrazo_FaltaOOutroTipo() =>
        CausasNaEtapa(EtapaQueClassificaEAnalisa(RecursoSemPrazo(AtoDoResultado, Procedimento(0, TipoMotivoDeDecisao.Classificacao))))
            .Should().Equal(("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo), ("/etapas/0/recursos", DaEtapa.Ausente));

    [Fact(DisplayName = "Na fase, o procedimento com a regra fora do catálogo cobre o tipo dele, e falta o procedimento do outro tipo")]
    public void Fase_RegraDoProcedimentoRecusada_FaltaOOutroTipo() =>
        CausasDaFase(FaseQueClassificaEAnalisa(FaseComRegra(Ancorada(), ForaDoCatalogo(Procedimento(0, TipoMotivoDeDecisao.Classificacao)))))
            .Should().Equal(($"{ProcedimentosDaFase}/0/regra/codigo", DaFase.Desconhecido), (RegraDeRecursoDaFase, DaFase.Ausente));

    [Fact(DisplayName = "Com a regra de recurso da fase recusada e sem procedimento, a fase é recusada pela falta de procedimento")]
    public void Fase_RegraRecusadaSemProcedimento_Ausente() =>
        CausasDaFase(FaseComRegra(new("REGRA-DIGITADA", "v1"))).Should().Equal(
            ("/cronograma/fases/0/regraRecurso/regraCodigo", FaseCronogramaErrorCodes.RegraDeRecursoInvalida), (RegraDeRecursoDaFase, DaFase.Ausente));

    [Theory(DisplayName = "A regra de prazo sem publicação de referência é recusada, e o prazo continua conferido")]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void RegraDePrazoSemPublicacao_RecusadaEPrazoConferido(int prazo, bool prazoRecusado) =>
        CausasDosRecursos(Recurso(0).ComRegraDoRecurso(new(RegraDePrazoSemPublicacao, "v1"))
                .ComParametros(ParametrosDoRecursoDeTeste.Declarados(prazo, UnidadePrazo.DiasUteis) with { FormularioCodigo = FormularioDoRecurso }))
            .Should().Equal(prazoRecusado
                ? [("/etapas/0/recursos/0/regraCodigo", "RecursoDaEtapa.RegraCatalogoInvalida"), ("/etapas/0/recursos/0/prazoValor", PrazoNaoPositivo)]
                : [("/etapas/0/recursos/0/regraCodigo", "RecursoDaEtapa.RegraCatalogoInvalida")]);

    private static FaseNoDocumento FaseQueClassificaEAnalisa(FaseNoDocumento fase) =>
        fase with { Publicacoes = fase.Publicacoes with { TiposDeDecisao = ["CLASSIFICACAO", "ANALISE_DOCUMENTAL"] } };

    private static EtapaNoDocumento EtapaQueClassificaEAnalisa(params RecursoDaEtapaNoDocumento[] recursos) =>
        EtapaComRecursos(recursos) with { TiposDeDecisao = ["CLASSIFICACAO", "ANALISE_DOCUMENTAL"] };

    private const string ProcedimentosDaFase = "/cronograma/fases/0/regraRecurso/procedimentosDeRecurso";
    private const string PublicacoesDaEtapa = "/etapas/0/publicacoesPrevistas";
    private const string RegraDeRecursoDaFase = "/cronograma/fases/0/regraRecurso";

    private static ReferenciaDeRegraNoDocumento Ancorada() => new(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1");

    private static ProcedimentoNoDocumento ForaDoCatalogo(ProcedimentoNoDocumento procedimento) =>
        procedimento with { Regra = new("PROCEDIMENTO-DIGITADO", "v1") };

    private static RecursoDaEtapaNoDocumento RecursoSemPrazo(string ato = AtoDoResultado, params ProcedimentoNoDocumento[] procedimentos) =>
        Recurso(0, ato, procedimentos).ComParametros(ParametrosDoRecursoDeTeste.Declarados(0m) with { FormularioCodigo = FormularioDoRecurso });

    private static FaseNoDocumento FaseComRegra(ReferenciaDeRegraNoDocumento regra, params ProcedimentoNoDocumento[] procedimentos)
    {
        FaseNoDocumento fase = DocumentoLidoDeTeste.Fase(0, "resultado", "RESULTADO").Publicando(Preliminar(0, AtoDoResultado));
        return fase with
        {
            Publicacoes = fase.Publicacoes with { TiposDeDecisao = ["CLASSIFICACAO"] },
            RegraDeRecurso = new(regra, AtoDoResultado, ParametrosDoRecursoDeTeste.Declarados(2m, UnidadePrazo.DiasUteis) with { FormularioCodigo = FormularioDoRecurso }, procedimentos),
        };
    }

    private static EtapaNoDocumento EtapaComRecursos(params RecursoDaEtapaNoDocumento[] recursos) =>
        Etapa(0, "prova", fase: FaseDaAvaliacao).Publicando(Preliminar(0, AtoDoResultado)).ComRecursos(recursos);

    // A etapa que decide a classificação e publica dois resultados preliminares, um para cada recurso.
    private static EtapaNoDocumento EtapaQueClassifica(params RecursoDaEtapaNoDocumento[] recursos) =>
        EtapaComRecursos(recursos).Publicando(Preliminar(0, AtoDoResultado), Preliminar(1, AtoDoDefinitivo)) with { TiposDeDecisao = ["CLASSIFICACAO"] };

    private static EtapaNoDocumento EtapaComProdutoRecusado(params RecursoDaEtapaNoDocumento[] recursos) =>
        EtapaComRecursos(recursos).Publicando(Preliminar(0, AtoDoResultado), Preliminar(1, "ATO-DIGITADO"));

    private static (string? Campo, string Codigo)[] CausasDosRecursos(params RecursoDaEtapaNoDocumento[] recursos) =>
        CausasNaEtapa(EtapaComRecursos(recursos));

    // Os cadastros conhecem as regras do processo de base e as do catálogo que a leitura do documento usou.
    private static CadastrosDaConfiguracao CadastrosDaLeitura() =>
        CadastrosDeTeste.Padrao.ComRegrasDo(ProcessoConformeFactory.Criar())
            .ComRegras(CadastrosDasEtapas().Catalogo.Regras).ComRegras(Cadastros().Catalogo.Regras);

    // As causas que impedem o congelamento, apontadas no documento, só as da lista dos recursos da etapa.
    private static (string? Campo, string Codigo)[] CausasNaEtapa(EtapaNoDocumento etapa, string lugar = "/etapas/0/recursos") =>
        Causas(ConfiguracaoDasEtapas(EtapasLidasDeTeste.Ler(etapa)), lugar);

    // As causas que impedem o congelamento, apontadas no documento, só as da regra de recurso da fase.
    private static (string? Campo, string Codigo)[] CausasDaFase(FaseNoDocumento fase) =>
        Causas(ComFormulario(Configuracao(Ler(Documento(fase)))), RegraDeRecursoDaFase);

    // A base não é um processo completo e tem recusas fora do recurso; o que se prova é o lugar do recurso, por inteiro.
    private static (string? Campo, string Codigo)[] Causas(ConfiguracaoDeclarada configuracao, string lugar) =>
    [
        .. PonteiroNoDocumento.Converter(CausasQueImpedemCongelar.De(configuracao, CadastrosDaLeitura()), configuracao.Origem)
            .Where(causa => causa.Field?.StartsWith(lugar, StringComparison.Ordinal) == true)
            .Select(static causa => (causa.Field, causa.Error.Code)),
    ];

    private static bool ItemDoProcedimentoNoPainel(EtapaNoDocumento etapa) =>
        ChecklistDeConformidade.AvaliarConformidade(ConfiguracaoDasEtapas(EtapasLidasDeTeste.Ler(etapa)), CadastrosDaLeitura())
            .Single(static item => item.Codigo == "cronograma_procedimento_de_recurso").Ok;

    private static ConfiguracaoDeclarada ConfiguracaoDasEtapas(EtapasLidas lidas) =>
        ComFormulario(DeclaracoesAdotadasDeTeste.Lida(
            Ler(Documento(Fase(0, FaseDaAvaliacao))).Cronograma.CronogramaFases, lidas.Etapas, Origem(lidas)));

    private static ConfiguracaoDeclarada ComFormulario(ConfiguracaoDeclarada configuracao)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(FormularioDoRecurso).Value!, cronograma.Fases[0].Id, false);
        FormularioProcesso formulario = FormularioProcesso.Criar(declarado, cronograma, null, FormularioDeTeste.Paginas()).Value!;
        ColetaDeclarada coleta = configuracao.Coleta;
        ColetaDeclarada nova = new(coleta.Campos, coleta.GruposColetados, [.. coleta.Formularios, formulario], coleta.TermosExigidos,
            coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        return new(configuracao.Identidade, configuracao.Cronograma, configuracao.Avaliacao, configuracao.Vagas,
            configuracao.Exigencias, nova, configuracao.DivulgacaoETaxa)
        { Origem = configuracao.Origem };
    }

    [Fact(DisplayName = "Controle: a mesma base com um recurso válido na etapa não tem causa no lugar do recurso")]
    public void Controle_EtapaComRecursoValido_SemCausaNoRecurso() => CausasDosRecursos(Recurso(0)).Should().BeEmpty();

    [Fact(DisplayName = "Controle: a mesma base com regra de recurso e procedimento válidos na fase não tem causa no lugar da regra")]
    public void Controle_FaseComRegraValida_SemCausaNaRegra() =>
        CausasDaFase(FaseComRegra(Ancorada(), Procedimento(0, TipoMotivoDeDecisao.Classificacao))).Should().BeEmpty();
}
