namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaInscricaoGravada;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class LeituraDaInscricaoComEnviosTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task Leitura_ComEnvios_UsaAsMesmasConsultasDaLeituraComum()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        RegistroDeConsultas comum = new();
        RegistroDeConsultas comEnvios = new();
        await using MonolitoDbContext contextoComum = cenario.CriarDbContext(comum);
        await using MonolitoDbContext contextoComEnvios = cenario.CriarDbContext(comEnvios);
        Inscricao? lida = await cenario.Repositorio(contextoComum).ObterPorIdAsync(inscricao.Id);
        (Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados)? enriquecida = await cenario.Repositorio(contextoComEnvios).ObterComEnviosAsync(inscricao.Id, [], CancellationToken.None);
        lida!.Id.Should().Be(enriquecida!.Value.Inscricao.Id);
        comEnvios.Comandos.Should().Equal(comum.Comandos);
    }

    private sealed class RegistroDeConsultas : DbCommandInterceptor
    {
        public List<string> Comandos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Comandos.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
