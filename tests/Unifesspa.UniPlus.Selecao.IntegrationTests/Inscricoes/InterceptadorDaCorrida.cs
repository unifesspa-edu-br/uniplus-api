namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class InterceptadorDaCorrida(InscricaoDbFixture fixture, Guid processo, string conta, bool descartar) : DbCommandInterceptor
{
    public InscricaoDto? Vencedora { get; private set; }
    public int Colisoes { get; private set; }
    public int ReleiturasDoDono { get; private set; }
    public int ConteudoAposReleitura { get; private set; }

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (Vencedora is null && ClassificacaoDaConsultaDaInscricao.TipoDaConsulta(command.CommandText) == "contas")
            await GravarVencedoraAsync();
        return result;
    }

    public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (eventData.Exception is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) Colisoes++;
        return base.CommandFailedAsync(command, eventData, cancellationToken);
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        string tipo = ClassificacaoDaConsultaDaInscricao.TipoDaConsulta(command.CommandText);
        if (Colisoes > 0 && ReleiturasDoDono == 0 && tipo != "dono")
            throw new InvalidOperationException("Consulta inesperada após a colisão.");
        if (Vencedora is not null && tipo == "dono")
            await RegistrarReleituraAsync();
        else if (ReleiturasDoDono > 0)
            RegistrarConteudo();
        return result;
    }

    private async Task GravarVencedoraAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        IUserContext usuario = CenarioDeInscricaoPublicada.UsuarioComCpf(PersonasDeTeste.FernandaDrumond);
        usuario.UserId.Returns(conta);
        Result<InscricaoDto> resultado = await new CenarioDeInscricaoPublicada(fixture).IniciarRascunhoAsync(db, processo, usuario);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        Vencedora = resultado.Value;
    }

    private async Task RemoverVencedoraAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await db.Set<InscricaoRecord>().Where(i => i.Id == Vencedora!.Id).ExecuteDeleteAsync();
    }

    private async Task RegistrarReleituraAsync()
    {
        ReleiturasDoDono++;
        if (descartar) await RemoverVencedoraAsync();
    }

    private void RegistrarConteudo()
    {
        ConteudoAposReleitura++;
        if (descartar || conta == "outra-conta")
            throw new InvalidOperationException("Consulta de conteúdo após a releitura do dono.");
    }
}
