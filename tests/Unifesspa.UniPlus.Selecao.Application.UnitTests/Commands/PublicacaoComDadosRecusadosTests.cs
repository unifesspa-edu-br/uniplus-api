namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

public sealed class PublicacaoComDadosRecusadosTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    [Fact]
    public async Task Publicar_ItemNaoColetavelEGrupoOpcional_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo com grupo");
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [Item(TipoDeCampo.SimOuNao)], [Grupo()]).IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([Derivacao()]).IsSuccess.Should().BeTrue();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(CatalogoDoGrupo());

        (Result resposta, _) = await servicos.PublicarAsync(processo.Id);

        resposta.Errors.Select(static erro => erro.Error.Code)
            .Where(static codigo => codigo is "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado" or ItemFormularioErrorCodes.OpcionalQueAlimentaRegra)
            .Should().Equal("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado", ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
    }

    [Fact]
    public async Task Publicar_DadoSoNaModalidadeAusenteEGrupoOpcional_RecusaNaOrdemCompleta()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeEGrupo();
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo).ComCatalogoDeDados(CatalogoDoGrupo());

        (Result resposta, IEnumerable<object> eventos) = await servicos.PublicarAsync(processo.Id);

        resposta.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            "ProcessoSeletivo.RegraDeModalidadeCitaDadoNaoColetado", "DadoColetado.PrecondicaoCitaDadoNaoColetado",
            "ProcessoSeletivo.ItemDoFormularioForaDeSecao", "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado",
            "ProcessoSeletivo.DadoCongeladoNaoEncontrado", "DocumentoExigido.DadoDeFormularioNaoAlcancado", ItemFormularioErrorCodes.OpcionalQueAlimentaRegra);
        resposta.Errors[4].Error.Message.Should().Contain("DADO_AUSENTE_MODALIDADE");
        eventos.Should().BeEmpty();
        await servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public void Conferir_MetadadoAusenteEDesempateForaDoProcesso_RecusaAmbos()
    {
        ProcessoSeletivo processo = ProcessoQueColetaODado(false, true);
        processo.DefinirCriteriosDesempate([Criterio()]).IsSuccess.Should().BeTrue();

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resultado = Conferir(processo);

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            "ProcessoSeletivo.DadoCongeladoNaoEncontrado", DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso);
    }

    [Fact]
    public void Conferir_MetadadoAusenteEGatilhoComOutroDadoForaDoProcesso_NaoRepeteCausa()
    {
        ProcessoSeletivo processo = ProcessoQueColetaODado(false, true);
        processo.DefinirItens([]).IsSuccess.Should().BeTrue();

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resultado = Conferir(processo);

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            "ProcessoSeletivo.DadoCongeladoNaoEncontrado", DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso);
        resultado.Errors[1].Origem.Should().Be(Dado);
    }

    private static ProcessoSeletivo ProcessoComModalidadeEGrupo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo com modalidade");
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [Item(TipoDeCampo.SimOuNao)], [Grupo()]).IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([Derivacao()]).IsSuccess.Should().BeTrue();
        DefinirModalidadeComDadoAusente(processo);
        return processo;
    }

    private static void DefinirModalidadeComDadoAusente(ProcessoSeletivo processo)
    {
        ConfiguracaoDistribuicaoVagas anterior = processo.DistribuicaoVagas.Single();
        ModalidadeSelecionada modalidade = ModalidadeComDadoAusente();
        ConfiguracaoDistribuicaoVagas oferta = OfertaComModalidade(anterior, modalidade);
        processo.DefinirDistribuicaoVagas([oferta], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
    }

    private static ModalidadeSelecionada ModalidadeComDadoAusente()
    {
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas([
            (0, CondicaoDnf.Criar("DADO_AUSENTE_MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!),
        ]).Value!;
        return ModalidadeSelecionada.Criar(
            ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.SuplementarAoTotal)
                with
            { RegraDeAplicabilidade = condicao }, 20).Value!;
    }

    private static ConfiguracaoDistribuicaoVagas OfertaComModalidade(ConfiguracaoDistribuicaoVagas anterior, ModalidadeSelecionada modalidade) =>
        ConfiguracaoDistribuicaoVagas.Criar(anterior.OfertaCursoOrigemId,
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = 20,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = anterior.RegraDistribuicao,
                Modalidades = [modalidade]
            },
            new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> Conferir(ProcessoSeletivo processo)
    {
        Dictionary<string, DadoCandidatoView> catalogo = CatalogoDoConjuntoBasico.Com([DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL"),
            DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL") with { Codigo = "PROFESSOR_RURAL" }])
            .ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal);
        return ConferenciaDosDadosAoCongelar.Conferir(processo, processo.Declaracao(), catalogo, CadastrosDeTeste.Para(processo), NenhumDado);
    }

    private static CriterioDesempate Criterio() => CriterioDesempate.Criar(
        1, ReferenciaRegra.De(RegraDeDesempate.CondicaoSobreDado.Codigo(), "v1", ProcessoSeletivoConformeBuilder.HashFixo),
        new ParametrosDesempatePredicadoDado(CondicaoDnf.Criar("PROFESSOR_RURAL", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)).Value!;

    private static GrupoColetado Grupo() => GrupoColetadoDeTeste.Agrupando("GRUPO_RURAL", 100)
        .NaSecao(FormularioDeTeste.Secao).ComObrigatoriedade(Obrigatoriedade.Nunca)
        .ComCampos(DadoColetadoDeTeste.Coletando("MEMBRO_RURAL", 0).ComObrigatoriedade(Obrigatoriedade.Sempre).Construir()).Construir();

    private static ConfiguracaoDerivacaoDado Derivacao() => ConfiguracaoDerivacaoDado.Criar("RESULTADO_RURAL",
        [RegraDerivacaoConfigurada.Criar(0, "SIM",
            [CondicaoRegraDerivacao.Criar(0, "RURAL_NA_FAMILIA", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;

    private static IDadoCandidatoReader CatalogoDoGrupo()
    {
        DadoCandidatoView modelo = CatalogoDoConjuntoBasico.Dados.Single(static dado => dado.Codigo == "DESEJA_NOME_SOCIAL");
        DadoCandidatoView membro = modelo with { Codigo = "MEMBRO_RURAL", Binding = "CAMPO_FORMULARIO:MEMBRO_RURAL", Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")) };
        DadoCandidatoView agregado = modelo with { Codigo = "RURAL_NA_FAMILIA", Binding = "RESUMO_DE_GRUPO:MEMBRO_RURAL", Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado) };
        IDadoCandidatoReader leitor = Substitute.For<IDadoCandidatoReader>();
        leitor.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([membro, agregado]));
        return leitor;
    }
}
