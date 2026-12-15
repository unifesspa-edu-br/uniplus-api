namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

/// <summary>
/// Cobertura da etapa em que o documento é coletado: ela precisa existir no processo, acontecer
/// na fase declarada pela exigência e não pode ser removida nem trocar de fase enquanto coleta.
/// </summary>
public sealed class ProcessoSeletivoDocumentosExigidosNaEtapaTests
{
    private static DocumentoExigido ExigenciaNaEtapa(Guid exigidoNaFaseId, Guid exigidoNaEtapaId, PapelDoFormularioDeTeste papel = PapelDoFormularioDeTeste.Inscricao) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "IDENTIDADE", "Documento de identidade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(exigidoNaFaseId, exigidoNaEtapaId, FormularioDeTeste.CodigoDoPapel(papel)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static EtapaProcesso EtapaMovidaParaAFase(EtapaProcesso etapa, string nome, string faseCodigo) =>
        EtapaProcesso.Reidratar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
            etapa.Id,
            new IdentificacaoDaEtapa(Nome: nome, Carater: etapa.Carater, TipoEtapa: etapa.TipoEtapa, Ordem: etapa.Ordem, FaseCodigo: faseCodigo),
            new DeclaracaoDaAvaliacaoDaEtapa(Peso: etapa.Peso, NotaMinima: etapa.NotaMinima, NotaMaxima: null, PassoDoLancamento: null, FormaDeAvaliacao: null, RegraConsolidacao: null, EscalaDeAtendimento: null),
            itens: null);

    [Fact(DisplayName = "Etapa da própria fase coleta o documento")]
    public void DefinirDocumentosExigidos_EtapaDaPropriaFase_Aceita()
    {
        FaseCronograma fase = Fase(1, "HABILITACAO");
        ProcessoSeletivo processo = ProcessoComFases(fase);
        EtapaProcesso etapa = Etapa("Comprovação de renda", "HABILITACAO", 1);
        AdicionarEtapas(processo, etapa);
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);

        Result resultado = DefinirRegrasDeDocumento(processo, ExigenciaNaEtapa(fase.Id, etapa.Id, PapelDoFormularioDeTeste.Habilitacao));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.DocumentosExigidos.Should().ContainSingle(d => d.ExigidoNaEtapaId == etapa.Id);
    }

    [Fact(DisplayName = "Etapa que não pertence ao processo é recusada, e o formulário que o processo não tem não recusa a gravação")]
    public void DefinirDocumentosExigidos_EtapaDeOutroProcesso_Recusa()
    {
        FaseCronograma fase = Fase(1, "HABILITACAO");
        ProcessoSeletivo processo = ProcessoComFases(fase);

        Guid etapaDoPedido = Guid.Parse("e7a9a000-0000-7000-8000-00000000e7a9");

        Result resultado = DefinirRegrasDeDocumento(processo, ExigenciaNaEtapa(fase.Id, etapaDoPedido, PapelDoFormularioDeTeste.Habilitacao));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.EtapaNaoPertenceAoProcesso");
        resultado.Error.Message.Should().Be("A etapa da exigência deve ser uma das etapas do processo.");
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regrasDeComprovacao[0].documento.momento.etapaId", "DocumentoExigido.EtapaNaoPertenceAoProcesso"));
    }

    [Fact(DisplayName = "Fase e etapa que o processo não tem são recusadas juntas, cada uma apontando o campo da exigência")]
    public void DefinirDocumentosExigidos_FaseEEtapaDeOutroProcesso_RecusaAsDuas()
    {
        ProcessoSeletivo processo = ProcessoComFases(Fase(1, "HABILITACAO"));

        Result resultado = DefinirRegrasDeDocumento(processo, ExigenciaNaEtapa(Guid.CreateVersion7(), Guid.CreateVersion7(), PapelDoFormularioDeTeste.Habilitacao));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regrasDeComprovacao[0].documento.momento.faseId", "DocumentoExigido.FaseNaoPertenceAoProcesso"),
            ("regrasDeComprovacao[0].documento.momento.etapaId", "DocumentoExigido.EtapaNaoPertenceAoProcesso"));
    }

    /// <summary>
    /// A etapa existe, mas acontece em outra fase — apontá-la diria que a habilitação
    /// coleta o documento no dia da prova.
    /// </summary>
    [Fact(DisplayName = "Etapa de outra fase do mesmo processo é recusada")]
    public void DefinirDocumentosExigidos_EtapaDeOutraFase_Recusa()
    {
        FaseCronograma habilitacao = Fase(1, "HABILITACAO");
        ProcessoSeletivo processo = ProcessoComFases(habilitacao, Fase(2, "AVALIACAO"));
        EtapaProcesso prova = Etapa("Prova objetiva", "AVALIACAO", 1);
        AdicionarEtapas(processo, prova);

        Result resultado = DefinirRegrasDeDocumento(processo, ExigenciaNaEtapa(habilitacao.Id, prova.Id, PapelDoFormularioDeTeste.Habilitacao));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.EtapaNaoPertenceAFase");
        resultado.Error.Message.Should().Be($"A etapa 'Prova objetiva' não acontece na fase '{habilitacao.TipoFaseNome}'.");
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regrasDeComprovacao[0].documento.momento.etapaId", "DocumentoExigido.EtapaNaoPertenceAFase"));
    }

    /// <summary>
    /// Remover a etapa deixaria a exigência apontando para uma etapa inexistente, e a
    /// coleta sem onde acontecer — mesma proteção que desempate e eliminação já têm.
    /// </summary>
    [Fact(DisplayName = "Etapa que coleta documento não pode ser removida")]
    public void DefinirEtapas_RemoveEtapaQueColetaDocumento_Recusa()
    {
        FaseCronograma fase = Fase(1, "HABILITACAO");
        ProcessoSeletivo processo = ProcessoComFases(fase);
        EtapaProcesso etapa = Etapa("Comprovação de renda", "HABILITACAO", 1);
        AdicionarEtapas(processo, etapa);
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        ExigirDocumentos(processo, ExigenciaNaEtapa(fase.Id, etapa.Id, PapelDoFormularioDeTeste.Habilitacao));

        Result resultado = processo.DefinirEtapas([Etapa("Entrevista", "HABILITACAO", 1)], new([]));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.EtapaReferenciadaPorExigenciaDocumental");
        resultado.Error.Message.Should().StartWith("A etapa \"Comprovação de renda\" coleta o documento");
        resultado.Error.Message.Should().NotContain(etapa.Id.ToString());
    }

    /// <summary>
    /// Manter o id não basta: a exigência declara a fase E a etapa em que o documento é
    /// coletado, e mover a etapa para outra fase a deixaria dizendo que a habilitação é
    /// coletada no dia da prova. É a mesma invariante que a definição da exigência impõe.
    /// </summary>
    [Fact(DisplayName = "Etapa que coleta documento não pode mudar de fase")]
    public void DefinirEtapas_MoveEtapaQueColetaDocumentoParaOutraFase_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComExigenciaNaEtapa(out EtapaProcesso etapa);

        // A MESMA etapa, com o MESMO id, só que com outro nome e em outra fase. A guarda de remoção não vê nada,
        // porque o id continua na lista.
        Result resultado = processo.DefinirEtapas([EtapaMovidaParaAFase(etapa, "Avaliação de renda", "AVALIACAO")], new([]));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("DocumentoExigido.EtapaNaoPertenceAFase");
        resultado.Error.Message.Should().StartWith("A etapa \"Comprovação de renda\" coleta o documento");
        resultado.Error.Message.Should().NotContain(etapa.Id.ToString());
    }

    private static ProcessoSeletivo ProcessoComExigenciaNaEtapa(out EtapaProcesso etapa)
    {
        FaseCronograma habilitacao = Fase(1, "HABILITACAO");
        ProcessoSeletivo processo = ProcessoComFases(habilitacao, Fase(2, "AVALIACAO"));
        etapa = Etapa("Comprovação de renda", "HABILITACAO", 1);
        AdicionarEtapas(processo, etapa);
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        ExigirDocumentos(processo, ExigenciaNaEtapa(habilitacao.Id, etapa.Id, PapelDoFormularioDeTeste.Habilitacao));
        return processo;
    }
}
