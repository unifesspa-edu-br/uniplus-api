namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class PublicarProcessoSeletivoCommandHandlerTests
{
    [Fact(DisplayName = "Dado reclassificado de PESSOAL para IDENTIFICADOR no catálogo publica como IDENTIFICADOR e a resposta é cifrada")]
    public async Task Handle_DadoReclassificadoNoCatalogo_PublicaComAClassificacaoViva()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);
        DadoColetado cpf = ReclassificarCpfComoPessoal(processo);

        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        cpf.ClassificacaoProtecao.Should().Be("IDENTIFICADOR");
        DefinicaoDaResposta.De(cpf.TipoDeCampo, cpf.ClassificacaoProtecao, dadoCodigo: "CPF").Cifrada.Should().BeTrue();
    }

    private static DadoColetado ReclassificarCpfComoPessoal(ProcessoSeletivo processo)
    {
        DadoColetado cpfDoCatalogoAntigo = processo.DadosColetados.Single(static f => f.DadoCodigo == "CPF");
        DadoColetado cpf = DadoColetadoDeTeste.Coletando("CPF", cpfDoCatalogoAntigo.Ordem)
            .ComRotulo(cpfDoCatalogoAntigo.Rotulo)
            .DoTipo(cpfDoCatalogoAntigo.TipoDeCampo)
            .ComFormato(cpfDoCatalogoAntigo.Formato)
            .ComObrigatoriedade(cpfDoCatalogoAntigo.Obrigatoriedade)
            .ComOrigem(cpfDoCatalogoAntigo.OrigemValores)
            .NaSecao(cpfDoCatalogoAntigo.PaginaCodigo)
            .Construir();
        processo.DefinirItens([.. processo.DadosColetados.Select(f => f.DadoCodigo == "CPF" ? cpf : f)]).IsSuccess.Should().BeTrue();
        DefinicaoDaResposta.De(cpf.TipoDeCampo, cpf.ClassificacaoProtecao, dadoCodigo: "CPF").Cifrada.Should().BeFalse("a cópia velha não cifra");
        return cpf;
    }

    private static void CatalogoComCorRacaDoProcesso(Mocks mocks) =>
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns([
            .. CatalogoDoConjuntoBasico.Com([]).Where(static f => f.Codigo != "COR_RACA"),
            CatalogoDoConjuntoBasico.Dados.Single(static f => f.Codigo == "COR_RACA") with { Nome = "Cor ou raça", FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.OpcoesDoProcesso) },
        ]);

    [Fact(DisplayName = "A cópia recopiada do catálogo é a que as verificações avaliam: fonte passada a PROCESSO recusa pela verificação de oferta")]
    public async Task Handle_FonteDeValoresMudaNoCatalogo_OsGatesAvaliamACopiaNova()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        CatalogoComCorRacaDoProcesso(mocks);

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Code.Should().Be("OpcoesDoDado.ConfiguracaoIncompleta");
        resposta.Error.Message.Should().Be("Para o dado Cor ou raça, preencha as opções.");
        mocks.Canonicalizer.DidNotReceiveWithAnyArgs().Canonicalizar(default!);
    }

    [Fact(DisplayName = "A publicação recusada por verificação posterior à recópia descarta o que a recópia mudou")]
    public async Task Handle_RecusaPosteriorARecopia_DescartaAsAlteracoes()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        CatalogoComCorRacaDoProcesso(mocks);
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento, unitOfWork: unitOfWork);

        resposta.IsFailure.Should().BeTrue();
        unitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await unitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "Booleano que vira categórico no catálogo recusa a publicação do item booleano, nomeando o campo")]
    public async Task Handle_BooleanoQueViraCategorico_RecusaOItem()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);
        DadoColetado item = processo.DadosColetados.Single(static f => f.DadoCodigo == "DESEJA_NOME_SOCIAL");
        item.TipoDeCampo.Should().Be(TipoDeCampo.SimOuNao);
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        CatalogoComNomeSocialCategorico(mocks);

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Code.Should().Be("ItemFormulario.TipoDeCampoIncoerenteComDominio");
        resposta.Error.Message.Should().Contain(item.Rotulo).And.Contain("Regrave o item");
        mocks.Canonicalizer.DidNotReceiveWithAnyArgs().Canonicalizar(default!);
    }

    private static void CatalogoComNomeSocialCategorico(Mocks mocks)
    {
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns([
            .. CatalogoDoConjuntoBasico.Com([]).Where(static f => f.Codigo != "DESEJA_NOME_SOCIAL"),
            CatalogoDoConjuntoBasico.Dados.Single(static f => f.Codigo == "DESEJA_NOME_SOCIAL") with { Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao) },
        ]);
    }

    [Fact(DisplayName = "Sem condição de gatilho, congela metadados dos demais dados citados e não coletados")]
    public async Task Handle_SemCondicaoDeGatilho_CongelaDadosCitados()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);

        EntradaCanonicalizacao? entradaCapturada = null;
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo, e => entradaCapturada = e);

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entradaCapturada.Should().NotBeNull();
        entradaCapturada!.DadosDeCatalogo.MetadadosDadosCongelados.Should().ContainKey("IDADE_NA_DATA_DO_ENVIO");
        _ = await mocks.DadoCandidatoReader.Received(1).ListarAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com condição de gatilho resolvida, MetadadosDadosCongelados carrega o metadado do dado citado")]
    public async Task Handle_ComCondicaoDeGatilhoResolvida_ResolveMetadadoDoDado()
    {
        // A modalidade do candidato vem da ampla concorrência que o processo oferta.
        ProcessoSeletivo processo = NovoProcessoConforme(out Guid faseId);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPorDado(faseId, "MODALIDADE"), 0).Value!])
            .IsSuccess.Should().BeTrue();

        EntradaCanonicalizacao? entradaCapturada = null;
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo, e => entradaCapturada = e);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[DadoModalidade() with { PontoResolucao = "RESULTADO_FINAL" }]));

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        ConferirMetadadosDaModalidade(entradaCapturada);
    }

    [Fact]
    public async Task Handle_DadoCitadoSomentePeloPublicoDaEtapa_PublicaECongelaMetadado()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out _);
        EntradaCanonicalizacao? entrada = null;
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo, e => entrada = e);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[DadoModalidade() with { PontoResolucao = "RESULTADO_FINAL" }]));

        (Result resposta, _) = await HandleAsync(mocks, processo, documento);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        ConferirMetadadosDaModalidade(entrada);
    }

    private static void ConferirMetadadosDaModalidade(EntradaCanonicalizacao? entradaCapturada)
    {
        entradaCapturada.Should().NotBeNull();
        entradaCapturada!.DadosDeCatalogo.MetadadosDadosCongelados.Should().NotBeNull();
        entradaCapturada.DadosDeCatalogo.MetadadosDadosCongelados.Should().ContainKey("MODALIDADE");
        ConferirMetadado(entradaCapturada.DadosDeCatalogo.MetadadosDadosCongelados!["MODALIDADE"]);
    }

    private static void ConferirMetadado(MetadadoDadoCongelado metadado)
    {
        metadado.Dominio.Should().Be(TipoDoDado.Opcao);
        metadado.Origem.Should().Be(OrigemDado.Calculado);
        metadado.Cardinalidade.Should().Be(QuantidadeDeValores.VariosValores);
        metadado.PontoResolucao.Should().Be("RESULTADO_FINAL");
        metadado.Binding.Should().Be("REGRA_DE_CALCULO:MODALIDADE");
        metadado.ValoresDominioDeclarados.Should().BeNull("MODALIDADE é escopo-processo — os valores vêm da oferta do processo, não de DadoValorDominio");
    }

    [Fact(DisplayName = "A publicação é recusada quando o dado do gatilho ou o tipo da exigência estão sem a proteção aprovada")]
    public async Task Handle_ItemSemProtecaoAprovada_Recusa()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out Guid faseId);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPorDado(faseId, "MODALIDADE"), 0).Value!])
            .IsSuccess.Should().BeTrue();
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        ITipoDocumentoReader tipos = ProtecoesPendentes(mocks);

        (Result resposta, IEnumerable<object> eventos) = await HandleAsync(mocks, processo, documento, tipos: tipos);

        resposta.Errors.Select(static e => e.Error.Code).Should().BeEquivalentTo(
            "ProcessoSeletivo.TipoDocumentoComProtecaoPendente", "ProcessoSeletivo.DadoComProtecaoPendente");
        eventos.Should().BeEmpty();
        mocks.Canonicalizer.DidNotReceiveWithAnyArgs().Canonicalizar(default!);
    }

    private static ITipoDocumentoReader ProtecoesPendentes(Mocks mocks)
    {
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[DadoModalidade() with { PontoResolucao = "RESULTADO_FINAL", ProtecaoAprovada = false }]));
        ITipoDocumentoReader tipos = Substitute.For<ITipoDocumentoReader>();
        tipos.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([CadastrosVivos.TipoDocumento("LAUDO_MEDICO") with { Protecao = CadastrosVivos.TipoDocumento("LAUDO_MEDICO").Protecao with { Aprovada = false } }]);
        return tipos;
    }

    [Fact(DisplayName = "Gatilho que cita dado que o processo deixou de derivar recusa a publicação")]
    public async Task Handle_GatilhoCitaDadoForaDoProcesso_Recusa()
    {
        const string derivado = "REGIME_DE_VAGA";
        ProcessoSeletivo processo = NovoProcessoConforme(out Guid faseId);
        RemoverDerivacaoReferenciada(processo, faseId, derivado);

        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[
                DadoModalidade() with { Codigo = derivado, Binding = $"REGRA_DE_CALCULO:{derivado}", PontoResolucao = "RESULTADO_FINAL" }]));

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.Error!.Code.Should().Be("PredicadoDnf.DadoNaoColetadoPeloProcesso");
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho);
    }

    [Fact(DisplayName = "Duas exigências com gatilho em dado que o processo deixou de derivar recebem uma recusa cada, no campo do dado")]
    public async Task Handle_DuasExigenciasComGatilhoForaDoProcesso_RecusaAsDuas()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out Guid faseId);
        DefinirExigenciasSobDerivadosRemovidos(processo, faseId, "REGIME_DE_VAGA", "OUTRO_REGIME");
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[
            DerivadoPorRegra("REGIME_DE_VAGA"), DerivadoPorRegra("OUTRO_REGIME")]));

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/documentosExigidos/exigencias/0/condicoes/0/0/codigoDoDado", "PredicadoDnf.DadoNaoColetadoPeloProcesso"),
            ("/documentosExigidos/exigencias/1/condicoes/0/0/codigoDoDado", "PredicadoDnf.DadoNaoColetadoPeloProcesso"));
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho);
    }

    private static DadoCandidatoView DerivadoPorRegra(string codigo) =>
        DadoModalidade() with { Codigo = codigo, Binding = $"REGRA_DE_CALCULO:{codigo}", PontoResolucao = "RESULTADO_FINAL" };

    private static void DefinirExigenciasSobDerivadosRemovidos(ProcessoSeletivo processo, Guid faseId, params string[] derivados)
    {
        processo.DefinirRegrasDerivacao(
            [.. derivados.Select(static derivado => ConfiguracaoDerivacaoDado.Criar(derivado, [RegraDerivacaoConfigurada.Criar(0, "AC", null).Value!]).Value!)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos(
            [.. derivados.Select((derivado, posicao) => RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPorDado(faseId, derivado), posicao).Value!)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([]).IsSuccess.Should().BeTrue();
    }

    private static void RemoverDerivacaoReferenciada(ProcessoSeletivo processo, Guid faseId, string derivado)
    {
        processo.DefinirRegrasDerivacao(
            [ConfiguracaoDerivacaoDado.Criar(derivado, [RegraDerivacaoConfigurada.Criar(0, "AC", null).Value!]).Value!]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPorDado(faseId, derivado), 0).Value!])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([]).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Derivado citado por gatilho herda a fase da dependência que o gatilho não cita")]
    public async Task Handle_DerivadoComDependenciaForaDoCronograma_Recusa()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out Guid faseId);
        ConfigurarDependenciaDaModalidade(processo, faseId);

        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);
        CatalogoComDependenciaForaDoCronograma(mocks);

        (Result resposta, IEnumerable<object> _) = await HandleAsync(mocks, processo, documento);

        resposta.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.FaseDoDadoForaDoCronograma);
    }

    private static void CatalogoComDependenciaForaDoCronograma(Mocks mocks)
    {
        DadoCandidatoView temRenda = DadoModalidade() with
        {
            Codigo = "TEM_RENDA",
            Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao),
            Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
            Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            PontoResolucao = "HABILITACAO",
            Binding = "CAMPO_FORMULARIO:TEM_RENDA",
            FonteValores = null,
        };
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>())
            .Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)[DadoModalidade() with { PontoResolucao = "RESULTADO_FINAL" }, temRenda]));
    }

    private static void ConfigurarDependenciaDaModalidade(ProcessoSeletivo processo, Guid faseId)
    {
        processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando("TEM_RENDA", 0)
                .ComRotulo("Tem renda?")
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .NaSecao(FormularioDeTeste.Secao)
                .Construir()]).IsSuccess.Should().BeTrue();
        processo.DefinirDistribuicaoVagas(
            [ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(PredicadoDnf.CriarDeCondicoesAgrupadas(
                [(0, CondicaoDnf.Criar("TEM_RENDA", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!)],
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPorDado(faseId, "MODALIDADE"), 0).Value!])
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Código de dado que não resolve no catálogo aborta a publicação ANTES de canonicalizar")]
    public async Task Handle_CodigoDeDadoNaoResolve_AbortaAntesDeCanonicalizar()
    {
        ProcessoSeletivo processo = NovoProcessoConforme(out Guid faseId);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPorDado(faseId, "DADO_INEXISTENTE"), 0).Value!])
            .IsSuccess.Should().BeTrue();

        // O catálogo (D4-bis) não conhece "DADO_INEXISTENTE": NovosMocks traz só o conjunto básico.
        (Mocks mocks, DocumentoAPublicar documento) = NovosMocks(processo);

        (Result resposta, IEnumerable<object> eventos) = await HandleAsync(mocks, processo, documento);

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Code.Should().Be("ProcessoSeletivo.DadoCongeladoNaoEncontrado");
        _ = mocks.Canonicalizer.DidNotReceive().Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
        eventos.Should().BeEmpty();
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho, "a publicação recusada não transita o processo");
    }
}
