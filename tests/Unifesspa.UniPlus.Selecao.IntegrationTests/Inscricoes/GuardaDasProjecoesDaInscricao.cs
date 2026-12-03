namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class GuardaDasProjecoesDaInscricao(params string[] permitidas) : DbCommandInterceptor
{
    public int Consultas { get; private set; }
    public bool PermitirConteudo { get; set; }
    public int LeiturasDeConteudo { get; private set; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        string tipo = ClassificacaoDaConsultaDaInscricao.TipoDaConsulta(command.CommandText);
        if (tipo == "conteudo") LeiturasDeConteudo++;
        if ((Consultas >= permitidas.Length || permitidas[Consultas] != tipo)
            && (!PermitirConteudo || Consultas < permitidas.Length))
            throw new InvalidOperationException("Consulta não permitida antes da conferência do dono.");
        Consultas++;
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

}
