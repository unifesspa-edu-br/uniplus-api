namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cada oferta de curso tem a distribuição de vagas dela, com as modalidades e as regras dela: a
/// avaliação da inscrição lê só as da oferta que o candidato escolheu, e a união de todas só quando
/// ele ainda não escolheu.
/// </summary>
public sealed class ContextoDaVersaoFixadaResolverTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();
    private static readonly Guid OfertaA = Guid.CreateVersion7();
    private static readonly Guid OfertaB = Guid.CreateVersion7();

    [Fact(DisplayName = "Quem escolheu a oferta A não concorre à modalidade que só a oferta B tem")]
    public async Task OfertaEscolhida_NaoRecebeAModalidadeExclusivaDaOutra()
    {
        ResultadoDaAvaliacaoDaInscricao daA = await AvaliarAsync(OfertaA, ofertaA: ["AC"], ofertaB: ["AC", "AC_FEM"]);

        CodigosDasModalidades(daA).Should().Equal("AC");
        CodigosDaDerivada(daA).Should().Equal("AC");
    }

    [Fact(DisplayName = "Quem escolheu a oferta B concorre à modalidade que só ela tem")]
    public async Task OfertaEscolhida_RecebeAsModalidadesDaPropriaOferta()
    {
        ResultadoDaAvaliacaoDaInscricao daB = await AvaliarAsync(OfertaB, ofertaA: ["AC"], ofertaB: ["AC", "AC_FEM"]);

        CodigosDasModalidades(daB).Should().Equal("AC", "AC_FEM");
        CodigosDaDerivada(daB).Should().Equal("AC", "AC_FEM");
    }

    [Fact(DisplayName = "Quem escolhe a segunda oferta não vê no formulário a modalidade exclusiva da primeira")]
    public async Task SegundaOferta_ModalidadeExclusivaDaPrimeira_NaoApareceNoDado()
    {
        ResultadoDaAvaliacaoDaInscricao resultado = await AvaliarAsync(OfertaB, ofertaA: ["AC", "AC_FEM"], ofertaB: ["AC"]);

        CodigosDaDerivada(resultado).Should().Equal("AC");
    }

    [Fact(DisplayName = "Sem oferta escolhida e com mais de uma distribuição, valem as modalidades de todas")]
    public async Task SemOferta_ComVariasDistribuicoes_UneAsModalidades()
    {
        ResultadoDaAvaliacaoDaInscricao semOferta = await AvaliarAsync(null, ofertaA: ["AC"], ofertaB: ["AC", "AC_FEM"]);

        CodigosDasModalidades(semOferta).Should().Equal("AC", "AC_FEM");
    }

    [Fact(DisplayName = "Num processo de uma oferta só, escolher a oferta ou não escolher dá a mesma avaliação")]
    public async Task UmaOfertaSo_EscolherNaoMudaNada()
    {
        ResultadoDaAvaliacaoDaInscricao escolhida = await AvaliarAsync(OfertaA, ofertaA: ["AC", "AC_FEM"], ofertaB: null);
        ResultadoDaAvaliacaoDaInscricao semOferta = await AvaliarAsync(null, ofertaA: ["AC", "AC_FEM"], ofertaB: null);

        CodigosDasModalidades(escolhida).Should().Equal("AC", "AC_FEM");
        CodigosDasModalidades(semOferta).Should().Equal(CodigosDasModalidades(escolhida));
    }

    [Fact(DisplayName = "Com duas opções, as modalidades saem da distribuição de cada oferta e a elegibilidade é a mesma")]
    public async Task DuasOpcoes_ModalidadesPorOpcao()
    {
        // A oferta A só tem a ampla concorrência; a B tem também a cota. A candidata cumpre a condição da cota.
        ResultadoDaAvaliacaoDaInscricao aPrimeiro = await AvaliarComOpcoesAsync(
            numeroDeOpcoes: 2, primeira: OfertaA, segunda: OfertaB, ofertaA: ["AC"], ofertaB: ["AC", "AC_FEM"]);
        ResultadoDaAvaliacaoDaInscricao bPrimeiro = await AvaliarComOpcoesAsync(
            numeroDeOpcoes: 2, primeira: OfertaB, segunda: OfertaA, ofertaA: ["AC"], ofertaB: ["AC", "AC_FEM"]);

        CodigosDasModalidades(aPrimeiro).Should().Equal("AC");
        aPrimeiro.ModalidadesSegundaOpcao!.Itens.Select(static m => m.Codigo).Should().Equal("AC", "AC_FEM");
        CodigosDasModalidades(bPrimeiro).Should().Equal("AC", "AC_FEM");
        bPrimeiro.ModalidadesSegundaOpcao!.Itens.Select(static m => m.Codigo).Should().Equal("AC");
    }

    [Fact]
    public async Task Avaliar_ComSegundaOpcao_DadoDasRegrasIgualAoResultado()
    {
        ResultadoDaAvaliacaoDaInscricao resultado = await AvaliarComOpcoesAsync(2, OfertaA, OfertaB, ["AC"], ["AC", "AC_FEM"]);

        DadoResolvido dado = resultado.Formulario.Dados[AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao];
        RespostaDeCampo.Codigos(dado.Valor!.Value).Should().Equal(resultado.ModalidadesSegundaOpcao!.Itens.Select(static m => m.Codigo));
    }

    [Fact]
    public async Task ComAModalidadeDaSegundaOpcao_SemSegundaOpcao_SubstituiValorAnterior()
    {
        ContextoDaVersaoFixada contexto = (await ResolverAsync(2, OfertaA, null, ["AC"], ["AC"])).Value!;
        EntradaDaAvaliacaoDaInscricao entrada = EntradaDaCandidata() with
        {
            DadosConhecidos = new Dictionary<string, DadoResolvido>(StringComparer.Ordinal)
            { [AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(new[] { "AC" })) },
        };

        (EntradaDaAvaliacaoDaInscricao atualizada, ModalidadesDeConcorrencia? segunda) = AvaliacaoDaInscricaoPorOpcao.ComAModalidadeDaSegundaOpcao(contexto, entrada);
        segunda.Should().BeNull();
        atualizada.DadosConhecidos[AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao].Estado.Should().Be(EstadoDado.NaoInformado);
    }

    [Fact]
    public async Task AvaliarFormulario_RascunhoComSegundaOpcao_UsaValorDaConsulta()
    {
        ContextoDaVersaoFixada contexto = ComTermoDaSegundaOpcao((await ResolverAsync(2, OfertaA, OfertaB, ["AC"], ["AC", "AC_FEM"])).Value!);
        EntradaDaAvaliacaoDaInscricao entrada = EntradaDaCandidata();
        PedidoDoRascunho pedido = new(new CenarioDosDocumentosDaInscricaoDeTeste().Rascunho(), contexto,
            new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
            new CorpoDoRascunho(new Dictionary<string, JsonElement>(entrada.Respostas), new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []));
        DadoResolvido rascunho = ConferenciaDoPedidoDoRascunho.AvaliarFormulario(pedido).Value!.Formulario.Dados[AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao];
        DadoResolvido consulta = AvaliacaoDaInscricaoPorOpcao.Avaliar(contexto, entrada).Value!.Formulario.Dados[AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao];
        RespostaDeCampo.Codigos(rascunho.Valor!.Value).Should().Equal(RespostaDeCampo.Codigos(consulta.Valor!.Value)!);
    }

    private static ContextoDaVersaoFixada ComTermoDaSegundaOpcao(ContextoDaVersaoFixada contexto)
    {
        PredicadoDnf condicao = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(
            AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao, Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!)]).Value!;
        DefinicaoFormulario anterior = contexto.Configuracao.Definicao;
        DefinicaoFormulario definicao = new(anterior.Paginas, [.. anterior.Termos, new DefinicaoTermo("SEGUNDA_OPCAO", condicao, Obrigatoriedade.Nunca)], anterior.Derivacoes, anterior.Agregados);
        return contexto with { Configuracao = contexto.Configuracao with { Definicao = definicao } };
    }

    [Fact(DisplayName = "A 2ª opção só conta se a versão fixada declara duas opções")]
    public async Task VersaoComUmaOpcao_IgnoraASegunda()
    {
        Result<ContextoDaVersaoFixada> contexto = await ResolverAsync(
            numeroDeOpcoes: 1, primeira: OfertaA, segunda: OfertaB, ofertaA: ["AC"], ofertaB: ["AC", "AC_FEM"]);

        contexto.Value!.Admitidas.OpcoesDeCurso.Numero.Should().Be(1);
        contexto.Value.ConfiguracaoDaSegundaOpcao.Should().BeNull();
        contexto.Value.Configuracao.ModalidadesOfertadas.Select(static m => m.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "A 2ª opção igual à 1ª, desconhecida ou sem 1ª não é avaliada: a recusa dela é do agregado")]
    public async Task SegundaOpcaoInvalida_NaoEAvaliada()
    {
        Result<ContextoDaVersaoFixada> igual = await ResolverAsync(2, OfertaA, OfertaA, ["AC"], ["AC", "AC_FEM"]);
        Result<ContextoDaVersaoFixada> desconhecida = await ResolverAsync(2, OfertaA, Guid.CreateVersion7(), ["AC"], ["AC", "AC_FEM"]);
        Result<ContextoDaVersaoFixada> semPrimeira = await ResolverAsync(2, null, OfertaB, ["AC"], ["AC", "AC_FEM"]);

        igual.Value!.ConfiguracaoDaSegundaOpcao.Should().BeNull();
        desconhecida.Value!.ConfiguracaoDaSegundaOpcao.Should().BeNull();
        semPrimeira.Value!.ConfiguracaoDaSegundaOpcao.Should().BeNull();
        semPrimeira.Value.Configuracao.ModalidadesOfertadas.Select(static m => m.Codigo).Distinct().Order(StringComparer.Ordinal)
            .Should().Equal("AC", "AC_FEM");
    }

    [Fact(DisplayName = "Com duas opções, o formulário vale para a união das distribuições das duas ofertas")]
    public async Task DuasOpcoes_ConfiguracaoDaUniaoDasOfertas()
    {
        Result<ContextoDaVersaoFixada> contexto = await ResolverAsync(
            numeroDeOpcoes: 2, primeira: OfertaA, segunda: OfertaB, ofertaA: ["AC"], ofertaB: ["AC_FEM"]);

        contexto.Value!.Configuracao.ModalidadesOfertadas.Select(static m => m.Codigo).Order(StringComparer.Ordinal)
            .Should().Equal("AC", "AC_FEM");
        contexto.Value.ConfiguracaoDaPrimeiraOpcao.ModalidadesOfertadas.Select(static m => m.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "Os termos admitidos unem os dos formulários da inscrição, cada um pelo formulário e pelo código, e deixam de fora os do formulário facultativo")]
    public void Admitidas_VariosFormulariosDaInscricao_ChaveiaOTermoPeloFormulario()
    {
        ConfiguracaoPublicada configuracao = FormularioDaInscricaoDeTeste.ConfiguracaoCom(
            new("INSCRICAO", Obrigatorio: true, [], ["VERACIDADE"]),
            new("COMPLEMENTO_DA_INSCRICAO", Obrigatorio: true, [], ["VERACIDADE"]),
            new("SOLICITACAO_DE_ISENCAO", Obrigatorio: false, [], ["LGPD_DA_ISENCAO"]));

        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);

        admitidas.Termos.Keys.Should().BeEquivalentTo(
            [new TermoNoFormulario("INSCRICAO", "VERACIDADE"), new TermoNoFormulario("COMPLEMENTO_DA_INSCRICAO", "VERACIDADE")]);
    }

    [Fact(DisplayName = "As respostas admitidas unem os itens dos formulários da inscrição e deixam de fora os do formulário facultativo")]
    public void Admitidas_VariosFormulariosDaInscricao_UneOsItens()
    {
        ConfiguracaoPublicada configuracao = FormularioDaInscricaoDeTeste.ConfiguracaoCom(
            new("INSCRICAO", Obrigatorio: true, ["NOME"], []),
            new("COMPLEMENTO_DA_INSCRICAO", Obrigatorio: true, ["ESCOLA"], []),
            new("SOLICITACAO_DE_ISENCAO", Obrigatorio: false, ["RENDA"], []));

        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao);

        admitidas.Definicoes.Keys.Should().BeEquivalentTo("NOME", "ESCOLA");
        admitidas.DoNivelSuperior.Should().BeEquivalentTo("NOME", "ESCOLA");
    }

    [Fact(DisplayName = "Com a lista de formulários informada, só os dados e os termos dela são admitidos")]
    public void Admitidas_FormulariosInformados_AdmiteSoOsDeles()
    {
        ConfiguracaoPublicada configuracao = FormularioDaInscricaoDeTeste.ConfiguracaoCom(
            new("INSCRICAO", Obrigatorio: true, ["NOME"], ["VERACIDADE"]),
            new("HABILITACAO", Obrigatorio: false, ["RENDA"], ["TERMO_DA_HABILITACAO"]));
        FormularioProcesso habilitacao = configuracao.Coleta.Formularios.Single(static f => f.Codigo.Valor == "HABILITACAO");

        RespostasAdmitidas admitidas = ContextoDaVersaoFixadaResolver.Admitidas(configuracao, [habilitacao]);

        admitidas.DoNivelSuperior.Should().Equal("RENDA");
        admitidas.Definicoes.Keys.Should().Equal("RENDA");
        admitidas.Termos.Keys.Should().Equal(new TermoNoFormulario("HABILITACAO", "TERMO_DA_HABILITACAO"));
    }

    private static string[] CodigosDasModalidades(ResultadoDaAvaliacaoDaInscricao avaliacao) =>
        [.. avaliacao.Modalidades.Itens.Select(static m => m.Codigo)];

    private static string[] CodigosDaDerivada(ResultadoDaAvaliacaoDaInscricao avaliacao) =>
        [.. (RespostaDeCampo.Codigos(avaliacao.Formulario.Dados[AvaliacaoDaInscricao.DadoDaModalidade].Valor!.Value) ?? []).Order(StringComparer.Ordinal)];

    private static async Task<Result<ContextoDaVersaoFixada>> ResolverAsync(
        int numeroDeOpcoes, Guid? primeira, Guid? segunda, string[] ofertaA, string[] ofertaB)
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracaoBase) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        ConfiguracaoPublicada configuracao = OfertasDeTeste.ComOpcoesDeCurso(
            OfertasDeTeste.ComDistribuicao(configuracaoBase, OfertasDeTeste.Distribuicao(OfertaA, ofertaA), OfertasDeTeste.Distribuicao(OfertaB, ofertaB)),
            numeroDeOpcoes);

        return await ResolverConfiguracaoAsync(versao, configuracao, primeira, segunda);
    }

    private static async Task<Result<ContextoDaVersaoFixada>> ResolverConfiguracaoAsync(
        VersaoConfiguracao versao, ConfiguracaoPublicada configuracao, Guid? primeira, Guid? segunda)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarVersao(repositorio, codecs, versao, configuracao);
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(repositorio, codecs)
            .ResolverAsync(versao.Id, ProcessoId, primeira, segunda, CancellationToken.None);
        contexto.IsSuccess.Should().BeTrue(contexto.Error?.Message);
        return contexto;
    }

    /// <summary>A candidata que cumpre a condição de <c>AC_FEM</c>, avaliada nas duas opções.</summary>
    private static async Task<ResultadoDaAvaliacaoDaInscricao> AvaliarComOpcoesAsync(
        int numeroDeOpcoes, Guid? primeira, Guid? segunda, string[] ofertaA, string[] ofertaB)
    {
        Result<ContextoDaVersaoFixada> contexto = await ResolverAsync(numeroDeOpcoes, primeira, segunda, ofertaA, ofertaB);

        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = AvaliacaoDaInscricaoPorOpcao.Avaliar(
            contexto.Value!,
            EntradaDaCandidata());
        avaliacao.IsSuccess.Should().BeTrue(avaliacao.Error?.Message);
        return avaliacao.Value!;
    }

    /// <summary>
    /// Avalia, na versão fixada, a candidata que cumpre a condição de <c>AC_FEM</c> depois de escolher
    /// <paramref name="ofertaEscolhida"/>.
    /// </summary>
    private static async Task<ResultadoDaAvaliacaoDaInscricao> AvaliarAsync(
        Guid? ofertaEscolhida, string[] ofertaA, string[]? ofertaB)
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracaoBase) = DivulgacaoDeTeste.VersaoConforme(ProcessoId);
        ConfiguracaoPublicada configuracao = OfertasDeTeste.ComDistribuicao(configuracaoBase, DistribuicaoDasOfertas(ofertaA, ofertaB));
        Result<ContextoDaVersaoFixada> contexto = await ResolverConfiguracaoAsync(versao, configuracao, ofertaEscolhida, null);

        Result<ResultadoDaAvaliacaoDaInscricao> avaliacao = AvaliacaoDaInscricao.Avaliar(
            contexto.Value!.Configuracao,
            EntradaDaCandidata());
        avaliacao.IsSuccess.Should().BeTrue(avaliacao.Error?.Message);
        return avaliacao.Value!;
    }
    private static ConfiguracaoDistribuicaoVagas[] DistribuicaoDasOfertas(string[] ofertaA, string[]? ofertaB) =>
        ofertaB is null ? [OfertasDeTeste.Distribuicao(OfertaA, ofertaA)]
            : [OfertasDeTeste.Distribuicao(OfertaA, ofertaA), OfertasDeTeste.Distribuicao(OfertaB, ofertaB)];

    private static EntradaDaAvaliacaoDaInscricao EntradaDaCandidata() =>
new EntradaDaAvaliacaoDaInscricao(
                new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    [OfertasDeTeste.DadoDaAcaoAfirmativa] = JsonSerializer.SerializeToElement(OfertasDeTeste.ValorDaAcaoAfirmativa),
                },
                new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal),
                new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal),
                Envio: null, Apresentacoes: EntradaDaAvaliacaoDaInscricao.SemApresentacoes,
                NaFaseDaInscricao: true);

}
