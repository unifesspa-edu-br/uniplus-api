namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Termos;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.AceitesPendentes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Autorizacao.Application.UnitTests.DoublesDePerfis;

public sealed class AceitesNoUsoTests
{
    private readonly ITermoDeConfidencialidadeRepository _termos = Substitute.For<ITermoDeConfidencialidadeRepository>();
    private readonly IConcessoesAtivasDoSujeito _concessoes = Substitute.For<IConcessoesAtivasDoSujeito>();
    private readonly UnidadeDeTrabalho _unidade = new();
    private readonly TimeProvider _relogio = new CenarioDaGovernancaDaVersao.RelogioFixo(TermosDeTeste.PublicadoEm);
    private readonly TermoDeConfidencialidade _termo = TermoDeConfidencialidade.RegistroInicial();
    private readonly Usuario _usuario = new(TermosDeTeste.Autor);

    [Fact]
    public async Task Listar_SemVersao_RetornaVazio()
    {
        Pendencias(Concessao());
        (await ListarAsync()).Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_SemPendencia_RetornaVazio()
    {
        Publicar();
        (await ListarAsync()).Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_VariasPendencias_AgrupaNaVersaoVigente()
    {
        VersaoDoTermoDeConfidencialidade versao = Publicar();
        ConcessaoAtiva primeira = Concessao();
        ConcessaoAtiva segunda = Concessao();
        Pendencias(primeira, segunda);
        AceitePendenteDto item = (await ListarAsync()).Value!.Should().ContainSingle().Subject;
        item.Versao.Id.Should().Be(versao.Id);
        item.Tipo.Codigo.Should().Be("TERMO_DE_CONFIDENCIALIDADE");
        item.Perfis.Select(static p => p.ConcessaoId).Should().Equal(primeira.ConcessaoId, segunda.ConcessaoId);
        await _concessoes.Received(1).ListarAsync(Arg.Any<UsuarioRef>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aceitar_VersaoInexistente_Recusa()
    {
        (await AceitarAsync(Guid.NewGuid())).Error!.Code.Should().Be(TermoErrorCodes.VersaoNaoEncontrada);
    }

    [Fact]
    public async Task Aceitar_SemPendencia_Recusa()
    {
        VersaoDoTermoDeConfidencialidade versao = Publicar();
        (await AceitarAsync(versao.Id)).Error!.Code.Should().Be(TermoErrorCodes.SemAceitePendente);
    }

    [Fact]
    public async Task Aceitar_VersaoAntiga_Recusa()
    {
        VersaoDoTermoDeConfidencialidade antiga = Publicar();
        Publicar("outra");
        Pendencias(Concessao());
        (await AceitarAsync(antiga.Id)).Error!.Code.Should().Be(TermoErrorCodes.VigenteAlterado);
    }

    [Fact]
    public async Task Aceitar_Pendencias_GravaIdentidadeEConcessoes()
    {
        VersaoDoTermoDeConfidencialidade versao = Publicar();
        ConcessaoAtiva primeira = Concessao();
        ConcessaoAtiva segunda = Concessao();
        Pendencias(primeira, segunda);
        Result<AceiteDoTermoNoUsoDto> resultado = await AceitarAsync(versao.Id);
        resultado.Value!.ConcessoesCobertas.Should().Equal(primeira.ConcessaoId, segunda.ConcessaoId);
        await _termos.Received(1).AdicionarAceiteAsync(Arg.Is<AceiteDoTermoDeConfidencialidade>(a =>
            a.PessoaContaId == TermosDeTeste.Autor.ContaId && a.ConcessoesCobertas.Count == 2), Arg.Any<CancellationToken>());
        _unidade.Gravacoes.Should().Be(1);
    }

    private VersaoDoTermoDeConfidencialidade Publicar(string marca = "primeira")
    {
        VersaoDoTermoDeConfidencialidade? anterior = _termo.VersaoVigenteId is null ? null : _ultima;
        VersaoDoTermoDeConfidencialidade nova = _termo.Publicar(TermosDeTeste.Conteudo(marca), TermosDeTeste.Autor, anterior, anterior?.Id, TermosDeTeste.PublicadoEm).Value!;
        _ultima = nova;
        _termos.ObterVigenteAsync(Arg.Any<CancellationToken>()).Returns(nova);
        _termos.ObterVersaoAsync(nova.Id, Arg.Any<CancellationToken>()).Returns(nova);
        _termos.ObterParaPublicarAsync(Arg.Any<CancellationToken>()).Returns((_termo, nova));
        return nova;
    }

    private VersaoDoTermoDeConfidencialidade? _ultima;

    private void Pendencias(params ConcessaoAtiva[] itens) =>
        _concessoes.ListarAsync(Arg.Any<UsuarioRef>(), Arg.Any<CancellationToken>()).Returns(itens);

    private static ConcessaoAtiva Concessao() => new(Guid.NewGuid(), Guid.NewGuid(), null, "Perfil", null, true, null, [])
    { AguardaAceiteDoTermo = true };

    private Task<Result<IReadOnlyList<AceitePendenteDto>>> ListarAsync() =>
        ListarAceitesPendentesQueryHandler.Handle(new(), _termos, _concessoes, _usuario, _relogio, CancellationToken.None);

    private Task<Result<AceiteDoTermoNoUsoDto>> AceitarAsync(Guid id) =>
        AceitarTermoDeConfidencialidadeNoUsoCommandHandler.Handle(new(id), _termos, _concessoes, _usuario, _unidade, _relogio, CancellationToken.None);
}
