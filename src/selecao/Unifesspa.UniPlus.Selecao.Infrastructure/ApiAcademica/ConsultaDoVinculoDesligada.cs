namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>A consulta num ambiente sem a API acadêmica configurada.</summary>
internal sealed class ConsultaDoVinculoDesligada : IConsultaDoVinculoAtivo
{
    public Task<ResultadoDaConsultaDoVinculo> ConsultarAsync(IReadOnlyCollection<Cpf> cpfs, CancellationToken cancellationToken)
    {
        QuantidadeDeCpfs.Conferir(cpfs);

        return cancellationToken.IsCancellationRequested
            ? Task.FromCanceled<ResultadoDaConsultaDoVinculo>(cancellationToken)
            : Task.FromResult<ResultadoDaConsultaDoVinculo>(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada));
    }
}
