namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Todo dado que uma condição do processo cita tem quantidade de valores no conteúdo que a publicação congela, porque a
/// resposta do processo publicado nunca lê o catálogo vivo. O conteúdo congelado é o que os produtores do congelamento
/// entregam: o item coletado, o dado derivado e o metadado do gatilho.
/// </summary>
public sealed class QuantidadesDoProcessoPublicadoTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private const string DadoColetado = "COR_RACA";
    private const string DadoDerivadoPeloProcesso = "PRETO_DECLARADO";
    private const string DadoDerivadoDoSistema = "MODALIDADE";
    private const string OpcaoPelaEscolaPublica = "OPTA_PELA_ESCOLA_PUBLICA";

    [Fact]
    public void Congelamento_DadoCitadoSomentePeloPublicoDaEtapa_CongelaMetadados()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        IReadOnlyList<DadoCandidatoView> catalogo = Catalogo();

        DadosCitadosNoProcesso.De(processo).Should().Contain(DadoDerivadoDoSistema);
        QuantidadesDosDadosCitados quantidades = QuantidadesDoConteudoCongelado(processo, catalogo);
        quantidades.Operador(DadoDerivadoDoSistema, Operador.Igual)
            .Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.VariosValores));
    }

    [Fact(DisplayName = "A condição de cada lugar do processo publicado cita dado que tem quantidade no conteúdo congelado")]
    public void DaVersao_TodoDadoCitadoEmCondicao_TemQuantidade()
    {
        (ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> catalogo) = ProcessoComUmaCondicaoEmCadaLugar();

        QuantidadesDosDadosCitados quantidades = QuantidadesDoConteudoCongelado(processo, catalogo);

        IReadOnlyCollection<string> citados = DadosCitadosNoProcesso.De(processo);
        citados.Should().Contain([DadoColetado, DadoDerivadoPeloProcesso, DadoDerivadoDoSistema]);
        foreach (string dado in citados)
        {
            FluentActions.Invoking(() => quantidades.Operador(dado, Operador.Igual)).Should().NotThrow($"o dado '{dado}' é citado numa condição do processo publicado");
        }
    }

    [Fact(DisplayName = "A quantidade do dado derivado vem do dado derivado congelado, e a do coletado vem do tipo de campo do item")]
    public void DaVersao_QuantidadeDeCadaOrigem_VemDoConteudoCongelado()
    {
        (ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> catalogo) = ProcessoComUmaCondicaoEmCadaLugar();

        QuantidadesDosDadosCitados quantidades = QuantidadesDoConteudoCongelado(processo, catalogo);

        quantidades.Operador(DadoDerivadoDoSistema, Operador.Igual).Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.VariosValores));
        quantidades.Operador(DadoColetado, Operador.Igual).Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.ValorUnico));
    }

    [Fact]
    public void DaVersao_SemMetadadosDasRegrasFixas_UsaQuantidadeUnica()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");
        EnvelopeReidratado envelope = new(
            ConfiguracaoPublicadaDeTeste.DoProcesso(processo),
            DadosEdital.Criar("001/2026", DivulgacaoDeTeste.InicioDoPeriodo, DivulgacaoDeTeste.FimDoPeriodo,
                new Guid("01a0d640-0000-7000-8000-000000000b01")).Value!,
            new string('a', 64), "America/Belem", retificacao: null, conformidade: null, new DadosDeCatalogoDaConfiguracaoPublicada());
        QuantidadesDosDadosCitados quantidades = QuantidadesDosDadosDoProcesso.DaVersao(envelope);

        foreach (string dado in OpcaoPelasCotasDaLei.DependenciasDaOpcao.Concat(OrigemEscolar.DependenciasDoEgresso))
        {
            quantidades.Operador(dado, Operador.Igual).Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.ValorUnico));
        }
    }

    private static QuantidadesDosDadosCitados QuantidadesDoConteudoCongelado(ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> catalogo)
    {
        Dictionary<string, DadoCandidatoView> porCodigo = catalogo.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> metadados = ConferenciaDosDadosAoCongelar.Conferir(
            processo, processo.Declaracao(), porCodigo, CadastrosDeTeste.Para(processo).ComCatalogoDosDados(CatalogoDosDadosCitadosDoVivo.De(catalogo)), NenhumDado);
        metadados.IsSuccess.Should().BeTrue(metadados.Error?.Message);

        EnvelopeReidratado envelope = new(
            ConfiguracaoPublicadaDeTeste.DoProcesso(processo),
            DadosEdital.Criar("001/2026", DivulgacaoDeTeste.InicioDoPeriodo, DivulgacaoDeTeste.FimDoPeriodo, Guid.CreateVersion7()).Value!,
            new string('a', 64), "America/Belem", retificacao: null, conformidade: null,
            new DadosDeCatalogoDaConfiguracaoPublicada(
                MetadadosDadosCongelados: metadados.Value,
                DadosDerivadosCongelados: CongelamentoDosDadosDerivados.Resolver([.. catalogo], daVersaoVigente: null)));

        return QuantidadesDosDadosDoProcesso.DaVersao(envelope);
    }

    // As condições do processo: exibição do item, regra de derivação, gatilho de documento, aplicabilidade da modalidade,
    // enquadramento da homologação e critério de desempate, cada uma sobre um dado coletado ou derivado.
    private static (ProcessoSeletivo Processo, IReadOnlyList<DadoCandidatoView> Catalogo) ProcessoComUmaCondicaoEmCadaLugar()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Quantidades", HomologacaoEnquadradaPor(DadoDerivadoDoSistema), out Guid faseId);
        processo.DefinirDistribuicaoVagas(
            [ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(Condicao(DadoColetado, "PRETA"))], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
        processo.DefinirItens([DadoColetadoDeTeste.Coletando(OpcaoPelaEscolaPublica, 1).ExibidoQuando(Condicao(DadoColetado, "PRETA")).Construir()])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([DerivacaoDoPretoDeclarado()]).IsSuccess.Should().BeTrue();
        processo.DefinirCriteriosDesempate([CriterioSobre(DadoDerivadoPeloProcesso)]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaComGatilhoPor(faseId, DadoDerivadoDoSistema), 0).Value!])
            .IsSuccess.Should().BeTrue();

        return (processo, Catalogo());
    }

    // O processo tem só a fase do resultado final: todo dado do catálogo se resolve nela. O dado derivado pelo sistema tem
    // vários valores, para o teste distinguir a quantidade congelada da que o dado de um valor teria por omissão.
    private static IReadOnlyList<DadoCandidatoView> Catalogo() =>
    [
        .. CatalogoDoConjuntoBasico.Com([.. CadastrosVivos.DadosDeModalidade(), DadoDerivadoPeloProcessoNoCatalogo()])
            .Select(static f => f with
            {
                PontoResolucao = "RESULTADO_FINAL",
                Cardinalidade = f.Codigo == DadoDerivadoDoSistema ? CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores) : f.Cardinalidade,
            }),
    ];

    private static PredicadoDnf Condicao(string dado, string valor) => ExibicaoDeTeste.Quando(dado, Operador.Igual, valor);

    private static ConfiguracaoDerivacaoDado DerivacaoDoPretoDeclarado() =>
        ConfiguracaoDerivacaoDado.Criar(DadoDerivadoPeloProcesso, [
            RegraDerivacaoConfigurada.Criar(0, null, [
                CondicaoRegraDerivacao.Criar(0, DadoColetado, Operador.Igual, JsonSerializer.SerializeToElement("PRETA")).Value!,
            ]).Value!,
        ]).Value!;

    private static CriterioDesempate CriterioSobre(string dado) =>
        CriterioDesempate.Criar(
            1,
            ReferenciaRegra.De(RegraDeDesempate.CondicaoSobreDado.Codigo(), "v1", ProcessoSeletivoConformeBuilder.HashFixo),
            new ParametrosDesempatePredicadoDado(CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)).Value!;

    private static DocumentoExigido ExigenciaComGatilhoPor(Guid faseId, string dado) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe("LAUDO_MEDICO"))
            .ComTipo("DECLARACAO", "Declaração", "PESSOAL")
            .Condicional([CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!])
            .ComBasesLegais([DocumentoExigidoBaseLegal.Criar("Res. Unifesspa 532/2021, art. 12", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!])
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

    // A regra homologa a inscrição que tem resultado no retorno do INEP, no enquadramento do dado derivado pelo sistema.
    private static RegraDeHomologacaoDasInscricoes HomologacaoEnquadradaPor(string dado)
    {
        CondicaoDeHomologacao condicao = CondicaoDeHomologacao.Declarar(
            HomologacaoDasInscricoesDeTeste.CodigoDaConfirmacaoDoInep, 2024, null, Condicao(dado, "AC")).Value!;

        return RegraDeHomologacaoDasInscricoes.Declarar(
            HomologacaoDasInscricoesDeTeste.ResultadoDaFase, [HomologacaoDasInscricoesDeTeste.Alternativa(condicao)]);
    }

    private static DadoCandidatoView DadoDerivadoPeloProcessoNoCatalogo() =>
        CadastrosVivos.DadosDeModalidade()[0] with
        {
            Codigo = DadoDerivadoPeloProcesso,
            Binding = $"REGRA_DE_CALCULO:{DadoDerivadoPeloProcesso}",
            Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao),
            Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            FonteValores = null,
        };
}
