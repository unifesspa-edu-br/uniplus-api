namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

/// <summary>
/// A recusa do envio quando não dá para saber se um documento obrigatório é exigido porque falta um dado (UNI-REQ-0028).
/// </summary>
public sealed class ExigenciasSemDecisaoTests
{

    [Fact(DisplayName = "Documento obrigatório que depende de um dado não obtido é recusado, no campo da exigência")]
    public void DadoNaoObtido_Recusa()
    {
        DocumentoExigido laudo = Condicional(FaseDaHabilitacao, (ModalidadeDaConvocacao, true));

        FieldError recusa = Recusas(Configuracao(laudo), Respostas()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{laudo.Id}");
        recusa.Error.Code.Should().Be(PreenchimentoDaConvocacaoErrorCodes.ExigenciaSemDecisao);
        recusa.Error.Message.Should().Be("Não é possível saber se o documento 'Comprovante' é exigido, porque falta um dado.");
    }

    [Theory(DisplayName = "Com o dado obtido, a exigência segue a regra dos documentos, sem esta recusa")]
    [InlineData(true)]
    [InlineData(false)]
    public void DadoObtido_NaoRecusa(bool baixaRenda)
    {
        DocumentoExigido comprovante = Condicional(FaseDaInscricao, (BaixaRenda, true));

        Recusas(Configuracao(comprovante), Respostas((BaixaRenda, baixaRenda))).Should().BeEmpty();
    }

    [Fact(DisplayName = "Documento facultativo sem decisão não é recusado")]
    public void Facultativo_NaoRecusa() =>
        Recusas(ComRegrasSemGrupo([Regra(Exigencia("Declaração", obrigatorio: false, ModalidadeDaConvocacao))]), Respostas()).Should().BeEmpty();

    [Fact(DisplayName = "Exigência que depende de fase posterior não é recusada")]
    public void FasePosterior_NaoRecusa()
    {
        DocumentoExigido renda = Condicional(FaseDaHabilitacao, (ModalidadeDaConvocacao, true));

        Recusas(Configuracao(renda), Respostas(), naFaseDaInscricao: true).Should().BeEmpty();
    }

    [Fact(DisplayName = "A pergunta obrigatória sem resposta que decide a exigência gera uma recusa só, a da pergunta")]
    public void CampoJaRecusado_NaoRepete()
    {
        DocumentoExigido comprovante = Condicional(FaseDaInscricao, (BaixaRenda, true));

        Recusas(Configuracao(comprovante), Respostas(), recusados: [BaixaRenda]).Should().BeEmpty();
        Recusas(Configuracao(comprovante), Respostas(), recusados: [PediuFator]).Should().ContainSingle();
    }

    [Fact(DisplayName = "A exigência por pessoa é uma recusa por pessoa, menos para quem já teve o campo recusado")]
    public void PorPessoa_UmaRecusaPorPessoaSemExplicacao()
    {
        DocumentoExigido extrato = Condicional(FaseDaInscricao, (RendaDoMembro, true));
        OcorrenciaRespondida[] semResposta = [new("m1", Respostas()), new("m2", Respostas())];

        IReadOnlyList<FieldError> recusas = Recusas(
            Configuracao(extrato, repetePorFamilia: true), Respostas(), semResposta, recusados: [$"{Familia}.m1.{RendaDoMembro}"]);

        recusas.Select(static r => r.Field).Should().Equal($"documentos.{extrato.Id}.m2");
    }

    [Fact(DisplayName = "A data de nascimento recusada explica a exigência que depende da maioridade da mesma pessoa")]
    public void NascimentoRecusado_ExplicaAMaioridadeDaPessoa()
    {
        DocumentoExigido extrato = Condicional(FaseDaInscricao, (IdadeDoMembro.Maioridade, true));
        OcorrenciaRespondida[] semResposta = [new("m1", Respostas()), new("m2", Respostas())];

        IReadOnlyList<FieldError> recusas = Recusas(
            Configuracao(extrato, repetePorFamilia: true), Respostas(), semResposta, recusados: [$"{Familia}.m1.{IdadeDoMembro.Nascimento}"]);

        recusas.Select(static r => r.Field).Should().Equal($"documentos.{extrato.Id}.m2");
    }

    [Fact(DisplayName = "O campo recusado que decide se o grupo de pessoas aparece explica a exigência por pessoa")]
    public void CampoQueExibeOGrupoRecusado_NaoRepete()
    {
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo(
            [RegraDeComprovacao.CriarRegraDeDocumento(Geral(), 0, grupoDoFormularioParaRepeticao: Familia).Value!],
            exibicaoDaFamilia: QuandoPediuFator());

        Recusas(configuracao, Respostas()).Should().ContainSingle();
        Recusas(configuracao, Respostas(), recusados: [PediuFator]).Should().BeEmpty();
    }

    [Fact(DisplayName = "O grupo de quantidade mínima recusa uma vez só, com os documentos sem decisão")]
    public void GrupoDeQuantidadeMinima_UmaRecusaSo()
    {
        DocumentoExigido primeiro = Condicional(FaseDaHabilitacao, (ModalidadeDaConvocacao, true));
        DocumentoExigido segundo = Condicional(FaseDaHabilitacao, (ModalidadeDaConvocacao, false));

        FieldError recusa = Recusas(ComRegrasSemGrupo([UmDosDois(Regra(primeiro), Regra(segundo))]), Respostas()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{primeiro.Id}");
    }

    [Fact(DisplayName = "O documento sem decisão dispensado por um grupo já atendido não é recusado")]
    public void GrupoAtendido_NaoRecusa()
    {
        DocumentoExigido enviado = Geral();
        DocumentoExigido aguardando = Condicional(FaseDaInscricao, (ModalidadeDaConvocacao, true));

        Recusas(ComRegrasSemGrupo([UmDosDois(Regra(enviado), Regra(aguardando))]), Respostas(), apresentacoes: Enviados(enviado))
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "No grupo só de obrigatórios, um sem anexo e outro aguardando dado são recusados uma vez")]
    public void GrupoSoDeObrigatorios_PendenteESemDecisao_Recusa()
    {
        DocumentoExigido pendente = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: true, ModalidadeDaConvocacao);

        FieldError recusa = Recusas(NoGrupo(1, pendente, aguardando), Respostas()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{pendente.Id}");
        recusa.Error.Message.Should().Be(
            "Falta documento neste grupo. Anexe 'Diploma' e aguarde a verificação, ou informe o dado que decide se 'Histórico' é exigido.");
    }

    [Fact(DisplayName = "No grupo só de obrigatórios, o anexado cumpre o grupo e dispensa o que aguarda dado")]
    public void GrupoSoDeObrigatorios_UmAnexado_Aceita()
    {
        DocumentoExigido anexado = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: true, ModalidadeDaConvocacao);
        ConfiguracaoAvaliavel configuracao = NoGrupo(1, anexado, aguardando);

        DocumentoAvaliado dispensado = Avaliar(configuracao, Respostas(), naFaseDaInscricao: false, apresentacoes: Enviados(anexado))
            .Documentos.Itens.Single(d => d.Documento.Id == aguardando.Id);

        dispensado.Situacao.Should().Be(SituacaoDoDocumento.PodeSerExigido);
        dispensado.DispensadoPeloGrupo.Should().BeTrue();
        Recusas(configuracao, Respostas(), apresentacoes: Enviados(anexado)).Should().BeEmpty();
    }

    [Theory(DisplayName = "No grupo só de obrigatórios, o que aguarda dado recusa mesmo que o sem anexo não seja pedido")]
    [InlineData(1)]
    [InlineData(2)]
    public void GrupoSoDeObrigatorios_SemDecisaoBastaParaRecusar(int minimo)
    {
        DocumentoExigido anexado = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: true, ModalidadeDaConvocacao);
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, minimo, null), 0, [], [ForaDaContagem(anexado), Regra(aguardando)]).Value!;

        FieldError recusa = Recusas(ComRegrasSemGrupo([grupo]), Respostas(), apresentacoes: Enviados(anexado))
            .Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{aguardando.Id}");
    }

    [Fact(DisplayName = "No grupo, o obrigatório pendente com alternativa facultativa sem decisão é recusado uma vez, no campo dele")]
    public void ObrigatorioPendenteComFacultativoSemDecisao_Recusa()
    {
        DocumentoExigido pendente = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: false, ModalidadeDaConvocacao);

        FieldError recusa = Recusas(NoGrupo(1, pendente, aguardando), Respostas()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{pendente.Id}");
        recusa.Error.Code.Should().Be(PreenchimentoDaConvocacaoErrorCodes.ExigenciaSemDecisao);
        recusa.Error.Message.Should().Be(
            "Falta documento neste grupo. Anexe 'Diploma' e aguarde a verificação, ou informe o dado que decide se 'Histórico' é exigido.");
    }

    [Fact(DisplayName = "No grupo, o obrigatório sem decisão com alternativa facultativa pendente é recusado")]
    public void ObrigatorioSemDecisaoComFacultativoPendente_Recusa()
    {
        DocumentoExigido aguardando = Exigencia("Diploma", obrigatorio: true, ModalidadeDaConvocacao);
        DocumentoExigido pendente = Exigencia("Histórico", obrigatorio: false);

        FieldError recusa = Recusas(NoGrupo(1, aguardando, pendente), Respostas()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{aguardando.Id}");
        recusa.Error.Message.Should().Be("Não é possível saber se o documento 'Diploma' é exigido, porque falta um dado.");
    }

    [Fact(DisplayName = "Sem obrigatório sem anexo, a recusa do grupo aponta o obrigatório que espera o dado")]
    public void GrupoSemPendente_ApontaOObrigatorio()
    {
        DocumentoExigido facultativo = Exigencia("Certidão", obrigatorio: false, ModalidadeDaConvocacao);
        DocumentoExigido obrigatorio = Exigencia("Diploma", obrigatorio: true, ModalidadeDaConvocacao);

        FieldError recusa = Recusas(NoGrupo(1, facultativo, obrigatorio), Respostas()).Should().ContainSingle().Subject;

        recusa.Field.Should().Be($"documentos.{obrigatorio.Id}");
        recusa.Error.Message.Should().Be("Não é possível saber se o documento 'Diploma' é exigido, porque falta um dado.");
    }

    [Fact(DisplayName = "O grupo só de facultativos não é recusado")]
    public void GrupoSoDeFacultativos_NaoRecusa()
    {
        DocumentoExigido pendente = Exigencia("Diploma", obrigatorio: false);
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: false, ModalidadeDaConvocacao);

        Recusas(NoGrupo(1, pendente, aguardando), Respostas()).Should().BeEmpty();
    }

    [Fact(DisplayName = "No grupo de dois, com o obrigatório atendido, o facultativo sem decisão não é recusado")]
    public void ObrigatorioAtendidoNoGrupoDeDois_NaoRecusa()
    {
        DocumentoExigido atendido = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido pendente = Exigencia("Histórico", obrigatorio: false);
        DocumentoExigido aguardando = Exigencia("Certidão", obrigatorio: false, ModalidadeDaConvocacao);

        Recusas(NoGrupo(2, atendido, pendente, aguardando), Respostas(), apresentacoes: Enviados(atendido)).Should().BeEmpty();
    }

    [Fact(DisplayName = "No grupo por pessoa, só a pessoa com o obrigatório pendente é recusada")]
    public void GrupoPorPessoa_RecusaSoQuemTemObrigatorioPendente()
    {
        DocumentoExigido doMembro = Condicional(FaseDaInscricao, (RendaDoMembro, true));
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: false, ModalidadeDaConvocacao, FaseDaInscricao);
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [Regra(doMembro), Regra(aguardando)],
            grupoDoFormularioParaRepeticao: Familia).Value!]);

        IReadOnlyList<FieldError> recusas = Recusas(configuracao, Respostas(), Membros(("m1", true), ("m2", false)));

        recusas.Select(static r => r.Field).Should().Equal($"documentos.{doMembro.Id}.m1");
    }

    [Fact(DisplayName = "O grupo com documento já apontado como ausente não ganha outra recusa")]
    public void GrupoComDocumentoJaRecusado_NaoRepete()
    {
        DocumentoExigido pendente = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido doMesmoItem = Exigencia("Histórico", obrigatorio: true, ModalidadeDaConvocacao);
        DocumentoExigido outro = Exigencia("Certidão", obrigatorio: false);
        RegraDeComprovacao osDois = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], [Regra(pendente), Regra(doMesmoItem)]).Value!;
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([UmDosDois(osDois, Regra(outro))]);
        FieldError ausente = Avaliar(configuracao, Respostas(), naFaseDaInscricao: false).Documentos.RecusasDosAusentes().Single();

        ausente.Error.Code.Should().Be(InscricaoErrorCodes.DocumentoObrigatorioAusente);
        Recusas(configuracao, Respostas(), recusados: [ausente.Field!]).Should().BeEmpty();
    }

    [Fact(DisplayName = "No grupo, o obrigatório anexado que a contagem não confere não é pedido de novo")]
    public void ObrigatorioForaDaContagem_NaoRecusa()
    {
        DocumentoExigido anexado = Exigencia("Diploma", obrigatorio: true);
        DocumentoExigido aguardando = Exigencia("Histórico", obrigatorio: false, ModalidadeDaConvocacao);
        Recusas(ComRegrasSemGrupo([UmDosDois(ForaDaContagem(anexado), Regra(aguardando))]), Respostas(), apresentacoes: Enviados(anexado))
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "O anexo que destrava o grupo é pedido na exigência que recebe o arquivo")]
    public void Recusa_QueUsaOArquivoDeOutra_ApontaAQueRecebe()
    {
        DocumentoExigido historico = Exigencia("Histórico", obrigatorio: false);
        DocumentoExigido escola = EscolaQueUsaOArquivoDe(historico);
        DocumentoExigido declaracao = Exigencia("Declaração", obrigatorio: true, BaixaRenda);
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo(
        [
            Regra(historico),
            RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 1, [], [Regra(escola), Regra(declaracao)]).Value!,
        ]);

        Recusas(configuracao, Respostas()).Should().ContainSingle().Which.Field.Should().Be($"documentos.{historico.Id}");
        Recusas(configuracao, Respostas(), recusados: [$"documentos.{historico.Id}"]).Should().BeEmpty();
    }

    private static DocumentoExigido EscolaQueUsaOArquivoDe(DocumentoExigido historico) =>
        DocumentoExigido.Criar(ChaveLocal.Criar("escola_publica").Value!, new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(historico.TipoDocumentoOrigemId, "DOCUMENTO", "Escola pública", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(FaseDaHabilitacao.Id, null, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(true, null, []),
            new RequisitosDoDocumento(Qualquer, null, null, null), null, historico.Chave)).Value!;

    private static IReadOnlyList<FieldError> Recusas(
        ConfiguracaoAvaliavel configuracao,
        Dictionary<string, JsonElement> respostas,
        IReadOnlyList<OcorrenciaRespondida>? membros = null,
        string[]? recusados = null,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>>? apresentacoes = null,
        bool naFaseDaInscricao = false) => ExigenciasSemDecisao.Recusas(
            configuracao,
            Avaliar(configuracao, respostas, membros, naFaseDaInscricao, apresentacoes),
            [.. (recusados ?? []).Select(static campo => new FieldError(campo, new DomainError("outra", "outra recusa")))]);

    private static PredicadoDnf QuandoPediuFator() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(1, CondicaoDnf.Criar(PediuFator, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

    private static ConfiguracaoAvaliavel NoGrupo(int minimo, params DocumentoExigido[] documentos) => ComRegrasSemGrupo(
        [RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, minimo, null), 0, [], [.. documentos.Select(Regra)]).Value!]);

    /// <param name="dado">O dado de que a exigência depende; sem ele, ela vale para todos.</param>
    private static DocumentoExigido Exigencia(string nome, bool obrigatorio, string? dado = null, FaseCronograma? fase = null) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOCUMENTO", nome, "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia((fase ?? FaseDaHabilitacao).Id, null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(dado is null
                ? new AplicabilidadeDaExigencia(Aplicabilidade.Geral, [])
                : new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]))
            .ComIndeferimento(new IndeferimentoDoDocumento(obrigatorio, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static RegraDeComprovacao Regra(DocumentoExigido documento) => RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!;

    // Uma ocorrência nomeada, que a apresentação enviada não identifica: a regra fica pendente e a contagem não a confere.
    private static RegraDeComprovacao ForaDaContagem(DocumentoExigido documento) => RegraDeComprovacao.CriarRegraDeDocumento(
        documento, 0, criterioDeDistincao: CriterioDeDistincaoDasApresentacoes.Ocorrencia, ocorrenciasEsperadas: ["FRENTE"]).Value!;

    private static RegraDeComprovacao UmDosDois(RegraDeComprovacao primeiro, RegraDeComprovacao segundo) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [primeiro, segundo]).Value!;
}
