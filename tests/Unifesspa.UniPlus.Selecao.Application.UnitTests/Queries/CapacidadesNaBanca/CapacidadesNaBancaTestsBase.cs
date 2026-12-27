namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CapacidadesNaBanca;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CapacidadesNaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>O processo publicado e o verificador de acesso substituídos, e a consulta de capacidades sobre eles.</summary>
public abstract class CapacidadesNaBancaTestsBase
{
    private protected readonly Guid _processoId = Guid.CreateVersion7();
    private protected readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private protected readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private protected readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private protected readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private protected readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private protected readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly ICadastrosDaBancaReader _cadastrosDaAgenda = Substitute.For<ICadastrosDaBancaReader>();

    protected CapacidadesNaBancaTestsBase()
    {
        Responder(ResultadoDoAcesso.Negado);
        _cadastrosDaAgenda.ListarVersoesDasChamadasAsync(default, default).ReturnsForAnyArgs(Array.Empty<Guid>());
        ComRecursoPendente();
    }

    private protected void ComRecursoPendente(params Guid[] bancas) =>
        _julgamentos.ListarBancasComRecursoPendenteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(bancas.ToHashSet());

    private protected void Responder(ResultadoDoAcesso resultado) => _verificador
        .PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
        .Returns(resultado);

    private protected void Permitir(PermissaoSelecao permissao, Guid? bancaId = null)
    {
        string codigo = permissao.Codigo;
        _verificador
            .PodeAsync(
                Arg.Is<PermissionRequirement>(requisito => requisito.Permissao == codigo),
                Arg.Is<ResourceContext?>(recurso => bancaId == null || recurso!.Banca!.BancaId == bancaId),
                Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.Permitido);
    }

    private protected void Vigente(params FaseCronograma[] fases) =>
        Publicar(Configuracao(fases, [.. fases.Select(fase => EtapaDaNota(fase.Codigo))]));

    private protected void Publicar(ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(_processoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(_processos, _codecs, versao, configuracao);
        _processos.ObterVersaoVigenteAsync(_processoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);
    }

    private protected ResolvedorDoAtoDaBancaDaClassificacao ResolvedorDaClassificacao() =>
        new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo));

    private protected Task<Result<CapacidadesNaBancaDto>> ConsultarAsync() => ConsultarAsync(_verificador);

    private protected Task<Result<CapacidadesNaBancaDto>> ConsultarAsync(IVerificadorDeAcesso verificador) =>
        ObterCapacidadesNaBancaQueryHandler.Handle(
            new ObterCapacidadesNaBancaQuery(_processoId),
            new ResolvedorDoAtoDaBancaDoInep(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo)),
            new BancasEmQueAPessoaEmiteParecer(
                new ResolvedorDoAtoDaBancaDaHomologacao(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo)),
                ResolvedorDaClassificacao(), verificador),
            Avaliacao(verificador),
            new CapacidadesNaAgendaDasBancas(
                new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), _cadastrosDaAgenda, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo)),
                verificador, Substitute.For<ICadastroDaBancaRepository>()),
            new ResolvedorDoAtoDaBancaDeRecurso(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), _julgamentos, new RelogioFixo(DivulgacaoDeTeste.DentroDoPeriodo)),
            verificador,
            CancellationToken.None);

    private BancasEmQueAPessoaAvalia Avaliacao(IVerificadorDeAcesso verificador) => new(
        new(new ConfiguracaoVigenteDoProcesso(_processos, _codecs), DivulgacaoDeTeste.Relogio),
        new(verificador, _designacoes, new AutoriaDoAto(_usuario, DivulgacaoDeTeste.Relogio)), verificador);
}
