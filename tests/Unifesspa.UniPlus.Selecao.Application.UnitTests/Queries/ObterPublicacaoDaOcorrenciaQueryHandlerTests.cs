namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ObterPublicacaoDaOcorrenciaQueryHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_CicloInvalido_DevolveNaoEncontrado(int ciclo)
    {
        CenarioDaConsultaDaOcorrencia cenario = new();

        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await cenario.Consultar(cenario.BancaId, ciclo: ciclo);

        resultado.Error!.Code.Should().Be(AtoDoProcessoErrorCodes.NaoEncontrado);
        await cenario.ConferirLeiturasNaoRealizadasAsync();
    }

    [Fact]
    public async Task Handle_VersaoAnteriorIlegivel_DevolvePublicacao()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso original = cenario.Publicar(cenario.BancaId);
        cenario.AdicionarVersaoIlegivel();
        cenario.ConfigurarPublicacao(cenario.BancaId, 1, original);

        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await cenario.Consultar(cenario.BancaId);

        resultado.Value!.Single().Id.Should().Be(original.Id);
        await cenario.ConferirLeiturasNaoRealizadasAsync();
    }

    [Fact(DisplayName = "Depois de uma retificação, a publicação da chamada continua sendo lida pelo item da versão que ela fixou")]
    public async Task Handle_RetificacaoDepoisDaChamada_DevolvePublicacao()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso original = cenario.Publicar(cenario.BancaId);
        cenario.ConfigurarPublicacao(cenario.BancaId, 1, original);
        cenario.Retificar();

        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await cenario.Consultar(cenario.BancaId);

        resultado.Value!.Single().Id.Should().Be(original.Id);
    }

    [Fact]
    public async Task Handle_PublicacaoComCorrecoes_DevolveOriginalESequencia()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso original = cenario.Publicar(cenario.BancaId);
        AtoDoProcesso correcao = cenario.Publicar(cenario.BancaId, original.Id);
        cenario.ConfigurarPublicacao(cenario.BancaId, 1, original, correcao);

        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await cenario.Consultar(cenario.BancaId);

        resultado.Value!.Select(a => a.Id).Should().Equal(original.Id, correcao.Id);
        resultado.Value![0].CicloDoItem.Should().Be(1);
    }

    [Fact]
    public async Task Handle_CicloDoisComAntecessora_SelecionaEMapeiaPublicacao()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso primeira = cenario.Publicar(cenario.BancaId);
        AtoDoProcesso segunda = cenario.Publicar(cenario.BancaId, ciclo: 2, antecessora: primeira.Id);
        cenario.ConfigurarPublicacao(cenario.BancaId, 2, segunda);

        AtoDoProcessoDto resultado = (await cenario.Consultar(cenario.BancaId, ciclo: 2)).Value!.Single();

        resultado.Id.Should().Be(segunda.Id);
        resultado.CicloDoItem.Should().Be(2);
        resultado.PublicacaoSubstituidaId.Should().Be(primeira.Id);
    }

    [Fact]
    public void Mapear_AtoSemContexto_PreservaCicloEAntecessoraLegados()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso primeira = cenario.Publicar(null, comContexto: false);
        AtoDoProcesso segunda = cenario.Publicar(null, ciclo: 2, antecessora: primeira.Id, comContexto: false);

        AtoDoProcessoDto resultado = cenario.Mapear(segunda);

        segunda.PublicacaoComContexto.Should().BeNull();
        resultado.CicloDoItem.Should().Be(2);
        resultado.PublicacaoSubstituidaId.Should().Be(primeira.Id);
    }

    [Fact]
    public async Task Handle_ConsolidadoEBanca_SelecionaOcorrenciasDistintas()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso consolidado = cenario.Publicar(null);
        AtoDoProcesso daBanca = cenario.Publicar(cenario.BancaId);
        cenario.ConfigurarPublicacao(null, 1, consolidado);
        cenario.ConfigurarPublicacao(cenario.BancaId, 1, daBanca);

        (await cenario.Consultar(null)).Value!.Single().Id.Should().Be(consolidado.Id);
        (await cenario.Consultar(cenario.BancaId)).Value!.Single().Id.Should().Be(daBanca.Id);
    }

    [Fact(DisplayName = "A banca que a unidade cadastrou recebe a publicação da banca do edital que é a origem dela")]
    public async Task Handle_BancaCadastrada_DevolveAPublicacaoDaOrigem()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso original = cenario.Publicar(cenario.BancaId);
        cenario.ConfigurarPublicacao(cenario.BancaId, 1, original);

        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await cenario.Consultar(cenario.Cadastrar(), publicaPor: cenario.BancaId);

        resultado.Value!.Single().Id.Should().Be(original.Id);
    }

    [Fact]
    public async Task Handle_ChamadaOuBancaInexistente_RecusaDaMesmaForma()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        cenario.Publicar(cenario.BancaId);
        Result<IReadOnlyList<AtoDoProcessoDto>> outraChamada = await cenario.ConsultarSemPublicacao(Guid.NewGuid());
        Result<IReadOnlyList<AtoDoProcessoDto>> outraBanca = await cenario.Consultar(Guid.NewGuid());

        outraChamada.Error!.Code.Should().Be(AtoDoProcessoErrorCodes.NaoEncontrado);
        outraBanca.Error.Should().BeEquivalentTo(outraChamada.Error);
    }

    [Fact(DisplayName = "Quem só publica na unidade da fase do item recebe a publicação dele")]
    public async Task Handle_UnidadeDaFaseDoItem_DevolvePublicacao()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Ceps.OrigemId);
        AtoDoProcesso original = cenario.Publicar(cenario.BancaId);
        cenario.ConfigurarPublicacao(cenario.BancaId, 1, original);

        (await cenario.Consultar(cenario.BancaId)).Value!.Single().Id.Should().Be(original.Id);
    }

    [Fact(DisplayName = "Quem não alcança a fase do item recebe a mesma recusa do item inexistente, sem leitura da publicação e com a negativa registrada")]
    public async Task Handle_SemAlcance_MesmaRecusaDoInexistente()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);

        Result<IReadOnlyList<AtoDoProcessoDto>> deOutraFase = await cenario.ConsultarSemAlcance();
        Result<IReadOnlyList<AtoDoProcessoDto>> inexistente = await cenario.ConsultarSemAlcance(Guid.CreateVersion7());

        deOutraFase.Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado()).And.Be(inexistente.Error);
        cenario.Acesso.Registrados.Should().HaveCount(3).And.OnlyContain(static r => !r.Permitido);
    }
}
