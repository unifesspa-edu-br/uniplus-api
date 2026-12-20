namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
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
    private readonly CenarioDaConsultaDosConflitos _cenario = new();

    [Fact]
    public async Task Listar_InscricoesEmVersoesDiferentes_UsaNomeDaVersaoDeCadaInscricao()
    {
        Guid oferta = Guid.NewGuid();
        VersaoConfiguracao primeira = PrepararVersao(oferta, "Curso A");
        VersaoConfiguracao segunda = PrepararVersao(oferta, "Curso B");
        _cenario.Processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([primeira, segunda]);
        ConflitoDoRetornoDoInep conflito = CenarioDaConsultaDosConflitos.CriarConflito(Guid.NewGuid(), primeira.Id, oferta, null);
        ConflitoDoRetornoDoInep outro = CenarioDaConsultaDosConflitos.CriarConflito(Guid.NewGuid(), segunda.Id, oferta, null);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync(conflito, outro);
        resultado.Single(c => c.Candidato.InscricaoId == conflito.Inscricao.Id).Cursos.Single().Oferta.Nome.Should().StartWith("Curso A");
        resultado.Single(c => c.Candidato.InscricaoId == outro.Inscricao.Id).Cursos.Single().Oferta.Nome.Should().StartWith("Curso B");
    }

    [Fact]
    public async Task Listar_VersaoSemNomesDasOfertas_PreservaOrdemDasOpcoes()
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        VersaoConfiguracao versao = PrepararVersao(Guid.NewGuid(), "Outro curso");
        _cenario.Processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([versao]);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync(CenarioDaConsultaDosConflitos.CriarConflito(Guid.NewGuid(), versao.Id, primeira, segunda));
        resultado.Single().Cursos.Select(c => (c.Oferta.Nome, c.Oferta.Ordem)).Should().Equal((null, 1), (null, 2));
    }

    [Fact]
    public async Task Listar_VersaoDaInscricaoIlegivel_PreservaCursosSemNomeEComOrdem()
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_cenario.Enem.ProcessoId);
        _cenario.Processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([versao]);
        _cenario.Codecs.LeAVersao(versao.SchemaVersion).Returns(true);
        _cenario.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("Envelope.Ilegivel", "Envelope ilegível.")));
        ConflitoDoRetornoDoInep conflito = CenarioDaConsultaDosConflitos.CriarConflito(Guid.NewGuid(), versao.Id, Guid.NewGuid(), Guid.NewGuid());
        _cenario.Leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs([conflito]);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(_cenario.Query("2025"), _cenario.Consulta(), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Single().Cursos.Select(c => (c.Oferta.Nome, c.Oferta.Ordem)).Should().Equal((null, 1), (null, 2));
        _cenario.Codecs.Received(1).Reidratar(versao);
    }

    [Fact]
    public async Task Listar_InscricaoComUmaOpcao_RetornaUmCursoNaPrimeiraOrdem()
    {
        Guid oferta = Guid.NewGuid();
        VersaoConfiguracao versao = PrepararVersao(oferta, "Curso A");
        _cenario.Processos.ObterVersoesPorIdsAsync(default!, default).ReturnsForAnyArgs([versao]);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync(CenarioDaConsultaDosConflitos.CriarConflito(Guid.NewGuid(), versao.Id, oferta, null));
        resultado.Single().Cursos.Should().ContainSingle().Which.Oferta.Ordem.Should().Be(1);
        resultado.Single().Cursos.Single().Oferta.Nome.Should().StartWith("Curso A");
    }

    private VersaoConfiguracao PrepararVersao(Guid oferta, string nome)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_cenario.Enem.ProcessoId);
        (_, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(_cenario.Enem.ProcessoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_cenario.Processos, _cenario.Codecs, versao,
            OfertasDeTeste.ComDistribuicao(configuracao, OfertasDeTeste.DistribuicaoDoCurso(oferta, nome, "AC")));
        return versao;
    }

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> ConsultarAsync(params ConflitoDoRetornoDoInep[] conflitos)
    {
        _cenario.Leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(conflitos);
        return (await ListarConflitosDoRetornoDoInepQueryHandler.Handle(
            _cenario.Query("2025"), _cenario.Consulta(), CancellationToken.None)).Value!;
    }
}
