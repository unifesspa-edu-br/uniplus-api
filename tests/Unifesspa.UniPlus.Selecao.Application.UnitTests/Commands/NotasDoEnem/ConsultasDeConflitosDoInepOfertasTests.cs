namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConsultasDeConflitosDoInepOfertasTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new(semFormularioDeInscricao: true, "2025");
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly ILeitorDosConflitosDoRetornoDoInep _leitor = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();

    [Fact]
    public async Task Listar_InscricoesEmVersoesDiferentes_UsaNomeDaVersaoDeCadaInscricao()
    {
        Guid oferta = Guid.NewGuid();
        VersaoConfiguracao primeira = PrepararVersao(oferta, "Curso A");
        VersaoConfiguracao segunda = PrepararVersao(oferta, "Curso B");
        _processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([primeira, segunda]);
        ConflitoDoRetornoDoInep conflito = CriarConflito(primeira.Id, oferta, null);
        ConflitoDoRetornoDoInep outro = CriarConflito(segunda.Id, oferta, null);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync(conflito, outro);
        resultado.Single(c => c.Candidato.InscricaoId == conflito.Inscricao.Id).Cursos.Single().Oferta.Nome.Should().StartWith("Curso A");
        resultado.Single(c => c.Candidato.InscricaoId == outro.Inscricao.Id).Cursos.Single().Oferta.Nome.Should().StartWith("Curso B");
    }

    [Fact]
    public async Task Listar_VersaoSemNomesDasOfertas_PreservaOrdemDasOpcoes()
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        VersaoConfiguracao versao = PrepararVersao(Guid.NewGuid(), "Outro curso");
        _processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([versao]);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync(CriarConflito(versao.Id, primeira, segunda));
        resultado.Single().Cursos.Select(c => (c.Oferta.Nome, c.Oferta.Ordem)).Should().Equal((null, 1), (null, 2));
    }

    [Fact]
    public async Task Listar_InscricaoComUmaOpcao_RetornaUmCursoNaPrimeiraOrdem()
    {
        Guid oferta = Guid.NewGuid();
        VersaoConfiguracao versao = PrepararVersao(oferta, "Curso A");
        _processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([versao]);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync(CriarConflito(versao.Id, oferta, null));
        resultado.Single().Cursos.Should().ContainSingle().Which.Oferta.Ordem.Should().Be(1);
        resultado.Single().Cursos.Single().Oferta.Nome.Should().StartWith("Curso A");
    }

    private VersaoConfiguracao PrepararVersao(Guid oferta, string nome)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_cenario.ProcessoId);
        (_, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(_cenario.ProcessoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao,
            OfertasDeTeste.ComDistribuicao(configuracao, OfertasDeTeste.DistribuicaoDoCurso(oferta, nome, "AC")));
        return versao;
    }

    private static ConflitoDoRetornoDoInep CriarConflito(Guid versao, Guid primeira, Guid? segunda) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), "123", versao, primeira, segunda), true,
            segunda is Guid oferta ? [primeira, oferta] : [primeira], [], []);

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> ConsultarAsync(params ConflitoDoRetornoDoInep[] conflitos)
    {
        _leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(conflitos);
        ContextoDaVersaoFixadaResolver contexto = new(_processos, _codecs);
        ConsultaDosConflitosDoInep consulta = new(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor,
            Substitute.For<IVerificadorDeAcesso>(), Substitute.For<ILoteDeNotasDoEnemRepository>(), contexto, TimeProvider.System);
        ListarConflitosDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId);
        return (await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query, consulta, CancellationToken.None)).Value!;
    }
}
