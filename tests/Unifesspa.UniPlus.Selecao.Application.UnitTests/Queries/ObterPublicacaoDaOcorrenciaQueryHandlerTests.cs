namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ObterPublicacaoDaOcorrenciaQueryHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Handle_CicloInvalido_RecusaAntesDeLer(int ciclo)
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IAtoDoProcessoRepository atos = Substitute.For<IAtoDoProcessoRepository>();
        LeituraDaPublicacaoDaOcorrencia leitura = new(new ConfiguracaoVigenteDoProcesso(processos, null!),
            new LeituraDosCiclosDosItens(atos, null!), null!, null!, TimeProvider.System);

        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await ObterPublicacaoDaOcorrenciaQueryHandler.Handle(
            new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ciclo), leitura, CancellationToken.None);

        resultado.Error!.Code.Should().Be("uniplus.validacao.faixa");
        await processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
        await atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
    }
    [Fact]
    public async Task Handle_PublicacaoComCorrecoes_DevolveOriginalESequencia()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        AtoDoProcesso original = cenario.Publicar(cenario.BancaId);
        AtoDoProcesso correcao = cenario.Publicar(cenario.BancaId, original.Id);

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

        (await cenario.Consultar(null)).Value!.Single().Id.Should().Be(consolidado.Id);
        (await cenario.Consultar(cenario.BancaId)).Value!.Single().Id.Should().Be(daBanca.Id);
    }

    [Fact]
    public async Task Handle_ChamadaOuBancaInexistente_RecusaDaMesmaForma()
    {
        CenarioDaConsultaDaOcorrencia cenario = new();
        cenario.Publicar(cenario.BancaId);
        Result<IReadOnlyList<AtoDoProcessoDto>> outraChamada = await cenario.Consultar(cenario.BancaId, Guid.NewGuid());
        Result<IReadOnlyList<AtoDoProcessoDto>> outraBanca = await cenario.Consultar(Guid.NewGuid());

        outraChamada.Error!.Code.Should().Be("AtoDoProcesso.NaoEncontrado");
        outraBanca.Error.Should().BeEquivalentTo(outraChamada.Error);
    }
}
