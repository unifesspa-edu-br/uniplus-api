namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LeituraDoDonoDeTeste
{
    internal static void ConfigurarLeituraDoDono(this IConsultasDaInscricaoDoDono repositorio, Inscricao inscricao)
    {
        repositorio.ObterDonoDaUltimaPorProcessoECpfAsync(inscricao.ProcessoSeletivoId, inscricao.Titular.Cpf, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(inscricao.Id, inscricao.Titular.ContaId));
        repositorio.ObterDonoDaAtivaPorProcessoECpfAsync(inscricao.ProcessoSeletivoId, inscricao.Titular.Cpf, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(inscricao.Id, inscricao.Titular.ContaId));
        repositorio.ObterPorIdECpfEContaAsync(inscricao.Id, inscricao.Titular.Cpf, inscricao.Titular.ContaId, Arg.Any<CancellationToken>())
            .Returns(inscricao);
    }
}
