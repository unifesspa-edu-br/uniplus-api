namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Com inscrição própria e classificação que calcula a nota localmente pelos pesos por área do ENEM, o
/// candidato escolhe na inscrição a edição do ENEM cujas notas a classificação usa: a publicação exige o
/// campo da edição, pedido a todo candidato, e as edições admitidas. Fora desse processo, nenhuma das duas
/// exigências vale.
/// </summary>
public sealed class EdicaoDoEnemNaInscricaoTests
{
    private const string ItemDoCampo = "formulario_inscricao_sem_edicao_enem";
    private const string ItemDasEdicoes = "classificacao_edicao_enem_nao_declarada";

    private static ProcessoSeletivo ProcessoDoEnem()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoConformeComEtapaQueCompoeNota();
        processo.DefinirClassificacao(ApoioDoEnemComCalculoLocal.ClassificacaoEnemLocal(QuadroPesoAreaEnemDeTeste.Completo()))
            .IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesSemLimites(
                EdicaoDoEnem.Dado, [OpcaoDoDado.Criar(EdicaoDoEnem.Dado, "2026", "ENEM 2026", 0).Value!])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DadoColetado CampoDaEdicao(
        Obrigatoriedade? obrigatoriedade = null, PredicadoDnf? exibicao = null, string secao = FormularioDeTeste.Secao) =>
        DadoColetadoDeTeste.Coletando(EdicaoDoEnem.Dado, FormularioDeTeste.PrimeiraOrdemDeInscricao)
            .ComRotulo("Qual edição do ENEM você vai usar?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComObrigatoriedade(obrigatoriedade ?? Obrigatoriedade.Sempre)
            .ExibidoQuando(exibicao)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
            .NaSecao(secao)
            .Construir();

    private static bool ItemOk(ProcessoSeletivo processo, string codigo) =>
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Single(i => i.Codigo == codigo).Ok;

    private static PredicadoDnf SeCasado() =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("ESTADO_CIVIL", Operador.Igual, JsonSerializer.SerializeToElement("CASADO")).Value!)]).Value!;

    [Theory(DisplayName = "Com ENEM e inscrição própria, a publicação e o checklist exigem o campo da edição no formulário de inscrição")]
    [InlineData(true)]
    [InlineData(false)]
    public void Publicacao_SemOCampoDaEdicao_Recusa(bool comOCampo)
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.DefinirItens(comOCampo ? [CampoDaEdicao()] : []).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        (pendencia?.Code).Should().Be(comOCampo ? null : FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
        ItemOk(processo, ItemDoCampo).Should().Be(comOCampo);
    }

    [Fact(DisplayName = "O campo da edição com obrigatoriedade condicional não pede a edição a todo candidato e é recusado")]
    public void Publicacao_CampoComObrigatoriedadeCondicional_Recusa()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.DefinirItens([CampoDaEdicao(obrigatoriedade: Obrigatoriedade.Quando(SeCasado()))]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code.Should().Be(FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
    }

    [Fact(DisplayName = "O campo da edição com exibição condicional não pede a edição a todo candidato e é recusado")]
    public void Publicacao_CampoComExibicaoCondicional_Recusa()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.DefinirItens(
            [CampoDaEdicao(exibicao: ExibicaoDeTeste.Quando("ESTADO_CIVIL", Operador.Igual, "CASADO"))])
            .IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code.Should().Be(FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
    }

    [Fact(DisplayName = "O campo da edição numa seção que se esconde não pede a edição a todo candidato e é recusado")]
    public void Publicacao_CampoEmSecaoCondicional_Recusa()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        FormularioProcesso inscricao = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        processo.DefinirFormulario(
                PapelDoFormularioDeTeste.Inscricao, inscricao.FaseId, inscricao.Titulo,
                [
                    FormularioDeTeste.Paginas()[0],
                    PaginaDoFormulario.Criar(new PaginaEstrutura(FormularioDeTeste.Secao, 1, TipoPaginaFormulario.Secao, null), "Dados", null, null, SeCasado()).Value!,
                    PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
                ])
            .IsSuccess.Should().BeTrue();
        processo.DefinirItens([CampoDaEdicao()]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code.Should().Be(FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
    }

    [Fact(DisplayName = "Com o resultado importado, a classificação baseada em ENEM não exige o campo da edição nem as edições admitidas")]
    public void Conformidade_ImportacaoExterna_NaoExigeEdicao()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS Importado", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        processo.DefinirClassificacao(ClassificacaoImportadaDoEnem()).IsSuccess.Should().BeTrue();

        IReadOnlyList<ItemConformidade> itens =
            ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo));

        itens.Should().NotContain(i => i.Codigo == ItemDasEdicoes);
        itens.Single(i => i.Codigo == ItemDoCampo).Ok.Should().BeTrue();
        PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(processo.Declaracao()).Should().BeNull();
    }

    [Fact]
    public void Conformidade_InscricaoPropriaComClassificacaoImportada_NaoExigeEdicoes()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoConformeComEtapaQueCompoeNota();
        processo.DefinirClassificacao(ClassificacaoImportadaDoEnem()).IsSuccess.Should().BeTrue();

        PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(processo.Declaracao()).Should().BeNull();
        ItemOk(processo, ItemDoCampo).Should().BeTrue();
        ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Should().NotContain(item => item.Codigo == ItemDasEdicoes);
    }

    [Fact]
    public void Publicacao_CampoDeEscolhaUnica_ExigeEdicoesComEscolhaMultipla()
    {
        ProcessoSeletivo processo = ProcessoComCampoDeEscolhaUnica();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code.Should().Be(FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
    }

    [Fact]
    public void Conformidade_CampoDeEscolhaUnica_ApresentaPendencia()
    {
        ProcessoSeletivo processo = ProcessoComCampoDeEscolhaUnica();

        ItemOk(processo, ItemDoCampo).Should().BeFalse();
    }

    [Fact]
    public void ConferirConfiguracaoDaRetificacao_CampoDeEscolhaUnica_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComCampoDeEscolhaUnica();

        ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors
            .Should().Contain(e => e.Error.Code == FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
    }

    private static ProcessoSeletivo ProcessoComCampoDeEscolhaUnica()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        DadoColetado campo = DadoColetadoDeTeste.Coletando(EdicaoDoEnem.Dado, FormularioDeTeste.PrimeiraOrdemDeInscricao)
            .DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).NaSecao(FormularioDeTeste.Secao).Construir();
        processo.DefinirItens([campo]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ConfiguracaoClassificacao ClassificacaoImportadaDoEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ProcessoConformeFactory.Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "a"),
            RegraOrdemAlocacao = ProcessoConformeFactory.Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "c"),
            BaseadoEmEnem = true,
        }).Value!;

    private static ConfiguracaoClassificacao ClassificacaoImportadaSemEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ProcessoConformeFactory.Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "a"),
            RegraOrdemAlocacao = ProcessoConformeFactory.Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "c"),
        }).Value!;

    [Fact(DisplayName = "A classificação que deixa de ser baseada em ENEM retira as edições do ENEM declaradas")]
    public void DefinirClassificacao_DeixaDeSerEnem_RetiraAsEdicoes()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();

        processo.DefinirClassificacao(ClassificacaoImportadaSemEnem()).IsSuccess.Should().BeTrue();

        processo.OpcoesDoProcesso(EdicaoDoEnem.Dado).Should().BeEmpty();
    }

    [Fact(DisplayName = "Voltar à classificação baseada em ENEM exige declarar as edições de novo")]
    public void DefinirClassificacao_VoltaAoEnem_ExigeDeclararAsEdicoes()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.DefinirClassificacao(ClassificacaoImportadaSemEnem()).IsSuccess.Should().BeTrue();

        processo.DefinirClassificacao(ApoioDoEnemComCalculoLocal.ClassificacaoEnemLocal(QuadroPesoAreaEnemDeTeste.Completo()))
            .IsSuccess.Should().BeTrue();

        ItemOk(processo, ItemDasEdicoes).Should().BeFalse();
    }

    private static DadoColetado ApelidoExibidoQuandoAEdicaoE2026() =>
        DadoColetadoDeTeste.Coletando("APELIDO", FormularioDeTeste.PrimeiraOrdemDeInscricao + 1)
            .ComRotulo("Apelido")
            .DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ExibidoQuando(ExibicaoDeTeste.Quando(EdicaoDoEnem.Dado, Operador.Igual, "2026"))
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();

    [Fact(DisplayName = "Deixar de ser ENEM é recusado quando uma condição viva cita uma edição, e as edições ficam")]
    public void DefinirClassificacao_EdicaoCitadaPorCondicao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        Result itens = processo.DefinirItens([CampoDaEdicao(), ApelidoExibidoQuandoAEdicaoE2026()]);
        itens.IsSuccess.Should().BeTrue(itens.Error?.Message ?? string.Join("; ", itens.Errors.Select(static e => e.Error.Message)));

        Result resultado = processo.DefinirClassificacao(ClassificacaoImportadaSemEnem());

        resultado.Errors.Should().ContainSingle(e =>
            e.Field == "baseadoEmEnem" && e.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada);
        processo.OpcoesDoProcesso(EdicaoDoEnem.Dado).Should().ContainSingle();
    }

    [Fact]
    public void DefinirClassificacao_EdicaoCitadaPorRegraDeDerivacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, EdicaoDoEnem.Dado, Operador.Igual, JsonSerializer.SerializeToElement("2026")).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, "SIM", [condicao]).Value!;
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoDado.Criar("RESULTADO", [regra]).Value!]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirClassificacao(ClassificacaoImportadaSemEnem());

        resultado.Errors.Should().ContainSingle(e => e.Field == "baseadoEmEnem" && e.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada);
        processo.OpcoesDoProcesso(EdicaoDoEnem.Dado).Should().ContainSingle();
    }

    [Fact]
    public void DefinirClassificacao_EdicaoCitadaPorAgregado_Recusa()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, "AGREGADO_ENEM", Operador.Igual, JsonSerializer.SerializeToElement("2026")).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, "SIM", [condicao]).Value!;
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoDado.Criar("RESULTADO", [regra]).Value!]).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirClassificacao(ClassificacaoImportadaSemEnem(), ["AGREGADO_ENEM"]);

        resultado.Errors.Should().ContainSingle(e => e.Field == "baseadoEmEnem" && e.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada);
        processo.OpcoesDoProcesso(EdicaoDoEnem.Dado).Should().ContainSingle();
    }

    [Fact]
    public void Planejar_SemReferencia_RetiraOpcoesELimitesDoEnem()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoEnemLocal(
            [ApoioConformidadePublicabilidadeEstrutural.OfertaAmpla(10, ApoioConformidadePublicabilidadeEstrutural.GrupoTecnologica)]);
        LimitesDeEscolhasDoDado limites = LimitesDeEscolhasDoDado.Criar(EdicaoDoEnem.Dado, 1, 2);
        LimitesDeEscolhasDoDado outros = LimitesDeEscolhasDoDado.Criar("OUTRO", 1, 2);

        Result<PlanoDaClassificacao> plano = RegrasDaClassificacao.Planejar(processo.Declaracao(), ClassificacaoImportadaSemEnem(), [limites, outros], []);

        plano.IsSuccess.Should().BeTrue();
        plano.Value!.Mudanca.OpcoesDeclaradas.Saem.Should().ContainSingle();
        plano.Value.Mudanca.LimitesDeEscolhas.Saem.Should().ContainSingle().Which.Should().BeSameAs(limites);
    }

    [Theory(DisplayName = "Sem classificação baseada em ENEM, a publicação e o checklist recusam o formulário que pede a edição")]
    [InlineData(true)]
    [InlineData(false)]
    public void Publicacao_CampoDaEdicaoSemEnem_Recusa(bool comOCampo)
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.DefinirItens(comOCampo ? [CampoDaEdicao()] : []).IsSuccess.Should().BeTrue();
        processo.DefinirClassificacao(ClassificacaoImportadaSemEnem()).IsSuccess.Should().BeTrue();

        DomainError? pendencia = CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo);

        (pendencia?.Code).Should().Be(comOCampo ? FormularioProcessoErrorCodes.EdicaoDoEnemSemClassificacaoEnem : null);
        ItemOk(processo, "formulario_edicao_enem_sem_classificacao_enem").Should().Be(!comOCampo);
    }

    [Fact(DisplayName = "Sem classificação baseada em ENEM, o campo da edição é recusado só por isso: não acusa também a falta de opções que ele deixou de ter")]
    public void Publicacao_CampoDaEdicaoSemEnem_NaoAcusaAFaltaDeOpcoes()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirClassificacao(ClassificacaoImportadaSemEnem()).IsSuccess.Should().BeTrue();
        processo.DefinirItens([CampoDaEdicao()]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracao.Causas(processo.Declaracao(), CadastrosDeTeste.Para(processo)).Select(static causa => causa.Error.Code)
            .Should().Equal(FormularioProcessoErrorCodes.EdicaoDoEnemSemClassificacaoEnem);
    }

    private static TermoExigidoFormulario TermoSemFormaDeAceite() => TermoExigidoFormulario.Criar(
            "DECLARACAO", 0,
            new VersaoTermoEscolhida(Guid.CreateVersion7(), Guid.CreateVersion7(), "TERMO_DE_TESTE", 1, "Declaração", "Texto", "Base legal", FormaAceite.ADefinir, new string('a', 64)),
            null, Obrigatoriedade.Sempre).Value!;

    [Fact(DisplayName = "Sem ENEM, o campo da edição vem antes do termo sem forma de aceite no checklist, na ordem em que a publicação recusa")]
    public void Checklist_CampoDaEdicaoSemEnem_NaOrdemDaPublicacao()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.DefinirItens([CampoDaEdicao()]).IsSuccess.Should().BeTrue();
        processo.DefinirTermos([TermoSemFormaDeAceite()]).IsSuccess.Should().BeTrue();
        processo.DefinirClassificacao(ClassificacaoImportadaSemEnem()).IsSuccess.Should().BeTrue();

        List<string> vermelhos = [.. ChecklistDeConformidade.AvaliarConformidade(processo.Declaracao(), CadastrosDeTeste.Para(processo))
            .Where(static i => !i.Ok).Select(static i => i.Codigo)];

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code
            .Should().Be(FormularioProcessoErrorCodes.EdicaoDoEnemSemClassificacaoEnem);
        vermelhos.IndexOf("formulario_edicao_enem_sem_classificacao_enem")
            .Should().BeGreaterThanOrEqualTo(0).And.BeLessThan(vermelhos.IndexOf("termo_exigido_sem_forma_de_aceite"));
    }

    [Fact(DisplayName = "Com inscrição própria e sem formulário de inscrição, faltam o formulário e as edições")]
    public void Conformidade_SemFormularioDeInscricao_ExigeEdicoesDoEnem()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();

        ItemOk(processo, "formulario_inscricao_ausente").Should().BeFalse();
        ItemOk(processo, ItemDoCampo).Should().BeFalse();
        PendenciasDosFormularios.PendenciaDaEdicaoDoEnem(processo.Declaracao())!.Code.Should().Be(FormularioProcessoErrorCodes.InscricaoSemEdicaoDoEnem);
    }
}
