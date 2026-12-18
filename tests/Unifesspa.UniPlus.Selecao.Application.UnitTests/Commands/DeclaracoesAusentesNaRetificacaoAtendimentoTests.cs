namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DeclaracoesAusentesNaRetificacaoAtendimentoTests
{
    [Fact]
    public void Publicar_SemProvaESemObjetoDeAtendimento_Aceita()
    {
        ProcessoSeletivo processo = CriarProcessoSemAtendimento();
        VersaoConfiguracao versao = PublicacaoDeTeste.Publicar(processo);
        processo.AtendimentoEspecializado.Should().BeNull();
        versao.Should().NotBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_SemProvaESemObjetoDeAtendimento_Aceita(bool iniciada)
    {
        ProcessoSeletivo processo = CriarProcessoSemAtendimento();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        if (iniciada) MarcarIniciada(cenario, processo.CronogramaFases.Single());
        processo.AtendimentoEspecializado.Should().BeNull();
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors));
    }

    private static ProcessoSeletivo CriarProcessoSemAtendimento()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.CriarSemAtendimento("PS 2026 — SiSU");
        processo.DefinirProvaPresencial(false, [], 100).IsSuccess.Should().BeTrue();
        processo.AtendimentoEspecializado.Should().BeNull();
        return processo;
    }

    [Fact]
    public async Task Retificar_ComProvaESemAtendimento_RecusaPorAtendimentoAusente()
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(true, false, false);
        await IncluirCidadeNoCatalogoAsync(cenario);
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(erro => erro.Origem == "atendimento_especializado_ausente");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_SemProvaESemAtendimento_Aceita(bool iniciada)
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(false, false, iniciada);
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors));
    }

    [Fact]
    public async Task Retificar_ComProvaEAtendimento_Aceita()
    {
        CenarioDeRetificacaoPublicada cenario = CriarCenario(true, true, false);
        await IncluirCidadeNoCatalogoAsync(cenario);
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors));
    }

    private static CenarioDeRetificacaoPublicada CriarCenario(bool prova, bool item, bool iniciada)
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        if (prova) DefinirCidade(processo);
        processo.DefinirProvaPresencial(prova, prova ? [new("1504208", "PA")] : [], 100).IsSuccess.Should().BeTrue();
        AtendimentoEspecializado atendimento = AtendimentoEspecializado.Criar([], item ? [RecursoOfertado.Criar(Guid.NewGuid(), "LEDOR", "Ledor")] : [], []).Value!;
        processo.DefinirAtendimentoEspecializado(atendimento).IsSuccess.Should().BeTrue();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, prova, item));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.Servicos.Geo.ConferirMunicipioAsync("1504208", "PA", Arg.Any<CancellationToken>()).Returns(Result<string>.Success("Marabá"));
        if (iniciada) MarcarIniciada(cenario, processo.CronogramaFases.Single());
        return cenario;
    }

    private static VersaoConfiguracao Publicar(ProcessoSeletivo processo, bool prova, bool item)
    {
        if (!prova) return PublicacaoDeTeste.Publicar(processo);
        MunicipiosConferidosNoGeo municipios = MunicipiosConferidosNoGeo.De(
            new Dictionary<string, ResultadoDoMunicipioNoGeo> { ["1504208"] = ResultadoDoMunicipioNoGeo.Conferido("Marabá") });
        if (item) return PublicacaoDeTeste.Publicar(processo, cadastros: CadastrosDeTeste.Para(processo).ComMunicipios(municipios));
        return PublicarComDeclaracaoAnterior(processo, municipios);
    }

    // A publicação atual recusa esse estado; outra declaração permite representar uma versão anterior.
    private static VersaoConfiguracao PublicarComDeclaracaoAnterior(ProcessoSeletivo processo, MunicipiosConferidosNoGeo municipios)
    {
        ProcessoSeletivo conforme = PublicacaoDeTeste.NovoProcessoConforme();
        DefinirCidade(conforme);
        conforme.DefinirProvaPresencial(true, [new("1504208", "PA")], 100).IsSuccess.Should().BeTrue();
        CenarioDeCongelamento dados = new() { Dados = PublicacaoDeTeste.DadosDoEdital(), Documento = new DocumentoCongelado(EnvelopeCongeladoDeTeste.SemAnexos(), "1.1", "canonical-json/sha256@v1", ProcessoSeletivoConformeBuilder.HashFixo), AtorUsuarioContaId = "user-conta-1", Relogio = new RelogioFixo(PublicacaoDeTeste.Agora) };
        Result<VersaoConfiguracao> resultado = processo.Publicar(dados, conforme.Declaracao(), CadastrosDeTeste.Para(conforme).ComMunicipios(municipios));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors));
        processo.DequeueDomainEvents();
        return resultado.Value!;
    }

    private static async Task IncluirCidadeNoCatalogoAsync(CenarioDeRetificacaoPublicada cenario)
    {
        IDadoCandidatoReader catalogo = cenario.Servicos.CatalogoDeDados;
        IReadOnlyList<DadoCandidatoView> existentes = await catalogo.ListarAsync(CancellationToken.None);
        DadoCandidatoView cidade = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.Opcao, "PESSOAL") with
        {
            Id = Guid.NewGuid(),
            Codigo = "CIDADE_DE_PROVA",
            Nome = "Cidade de prova",
            Binding = "CAMPO_FORMULARIO:CIDADE_DE_PROVA",
            Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            FonteValores = CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.MunicipiosProvaPresencial),
            Dependencias = [],
        };
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. existentes, cidade]);
    }

    private static void DefinirCidade(ProcessoSeletivo processo) =>
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("CIDADE_DE_PROVA", 0).DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComOrigem(OrigemValoresColeta.MunicipiosDaProvaPresencial).Construir()]).IsSuccess.Should().BeTrue();

    private static void MarcarIniciada(CenarioDeRetificacaoPublicada cenario, FaseCronograma fase) =>
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
}
