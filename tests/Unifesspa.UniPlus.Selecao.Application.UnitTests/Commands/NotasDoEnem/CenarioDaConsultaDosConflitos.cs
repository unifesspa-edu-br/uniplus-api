namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDaConsultaDosConflitos
{
    public CenarioDoEnemDeTeste Enem { get; set; } = new(true, "2025");
    public ILeitorDosConflitosDoRetornoDoInep Leitor { get; } = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
    public ILoteDeNotasDoEnemRepository Lotes { get; } = Substitute.For<ILoteDeNotasDoEnemRepository>();
    public IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    public IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();
    public ICifradorDeTextoSensivel Cifrador { get; } = Substitute.For<ICifradorDeTextoSensivel>();
    public TimeProvider Relogio { get; set; } = TimeProvider.System;

    public CenarioDaConsultaDosConflitos() => ComPermissoes(consultar: true, verIdentificadores: false);

    public void ComPermissoes(bool consultar, bool verIdentificadores) =>
        Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            PermissionRequirement requisito = chamada.ArgAt<PermissionRequirement>(0);
            bool permitido = requisito == PermissaoSelecao.DadosIdentificadoresConsultar.Requisito ? verIdentificadores : consultar;
            return permitido ? new DecisaoPermitida(null!, null!, null!) : DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, requisito);
        });

    public AcessoAosIdentificadoresDoInscritoPeloInep Acesso() => new(Verificador, new AcessoAsInscricoesExibidas(Verificador));

    public ConsultaDosConflitosDoInep Consulta() => new(
        Enem.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), Leitor, Acesso(), Lotes,
        new ContextoDaVersaoFixadaResolver(Processos, Codecs), Relogio, Cifrador);

    public ListarConflitosDoRetornoDoInepQuery Query(string edicao) =>
        new(Enem.ProcessoId, Enem.EtapaDoEnem.Id, edicao, Enem.VersaoId);

    public static ConflitoDoRetornoDoInep CriarConflito(Guid inscricao, Guid versao, Guid? primeira = null, Guid? segunda = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new(inscricao, "123", versao, primeira, segunda), true,
            primeira is Guid oferta ? segunda is Guid outra ? [oferta, outra] : [oferta] : [], [], []);
}
