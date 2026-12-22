namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

/// <summary>
/// As inscrições que participam da classificação, contra o Postgres real: só as enviadas do processo, numa consulta só e sem
/// CPF, com as opções de curso como foram gravadas e o instante do primeiro envio.
/// </summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class InscricoesParticipantesTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "Só a inscrição enviada do processo participa: o rascunho, a cancelada e a de outro processo ficam fora")]
    public async Task LerAsync_SoAsEnviadasDoProcesso()
    {
        Guid processo = Guid.CreateVersion7();
        Guid enviada = await InscreverAsync(processo, 0, SituacaoInscricao.Enviada);
        await InscreverAsync(processo, 1, SituacaoInscricao.Rascunho);
        await InscreverAsync(processo, 2, SituacaoInscricao.Cancelada);
        await InscreverAsync(Guid.CreateVersion7(), 0, SituacaoInscricao.Enviada);

        (await LerAsync(processo)).Select(static i => i.Id).Should().Equal(enviada);
    }

    [Fact(DisplayName = "Cada inscrição traz o número, a versão fixada e as opções de curso gravadas, com a da lista de espera, na ordem dos identificadores")]
    public async Task LerAsync_TrazOQueFoiGravado()
    {
        Guid processo = Guid.CreateVersion7();
        (Guid versao, Guid primeira, Guid segunda) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        Guid comDuasOpcoes = await InscreverComDuasOpcoesAsync(processo, versao, primeira, segunda);
        Guid outra = await InscreverAsync(processo, 1, SituacaoInscricao.Enviada);

        IReadOnlyList<InscricaoParticipante> lidas = await LerAsync(processo);

        lidas.Select(static i => i.Id).Should().Equal(new[] { comDuasOpcoes, outra }.Order());
        lidas.Single(i => i.Id == comDuasOpcoes).Should().Be(
            new InscricaoParticipante(comDuasOpcoes, "000501", versao, OpcoesDeCursoDaInscricao.Reidratar(primeira, segunda, segunda), PrimeiroEnvioEm: null));
    }

    [Fact(DisplayName = "Depois da correção reenviada, o instante continua o do primeiro envio")]
    public async Task LerAsync_ComReenvio_DevolveOPrimeiroEnvio()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        DateTimeOffset primeiro = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        ComprovanteInscricao envio = Enviar(inscricao, "000502", new ConteudoDoEnvio { Instante = primeiro }).Value!;
        ComprovanteInscricao correcao = Enviar(inscricao, "000502", new ConteudoDoEnvio { Instante = primeiro.AddHours(1) }).Value!;
        await _cenario.GravarAsync(inscricao, envio, correcao);

        (await LerAsync(inscricao.ProcessoSeletivoId)).Should().ContainSingle().Which.PrimeiroEnvioEm.Should().Be(primeiro);
    }

    [Fact(DisplayName = "Uma consulta só para todas as inscrições, sem o CPF")]
    public async Task LerAsync_UmaConsultaSemCpf()
    {
        Guid processo = Guid.CreateVersion7();
        for (int pessoa = 0; pessoa < 3; pessoa++) await InscreverAsync(processo, pessoa, SituacaoInscricao.Enviada);
        ConsultasFeitas consultas = new();
        await using MonolitoDbContext contexto = _cenario.CriarDbContext(consultas);

        (await new LeitorDasInscricoesParticipantes(contexto).LerAsync(processo)).Should().HaveCount(3);

        consultas.Textos.Should().ContainSingle().Which.Should().NotContain("cpf");
    }

    private async Task<IReadOnlyList<InscricaoParticipante>> LerAsync(Guid processo)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await new LeitorDasInscricoesParticipantes(contexto).LerAsync(processo);
    }

    private Task<Guid> InscreverComDuasOpcoesAsync(Guid processo, Guid versao, Guid primeira, Guid segunda) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(processo, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao: null)
        {
            NumeroDeInscricao = "000501",
            VersaoFormularioId = versao,
            OfertaCursoId = primeira,
            OfertaCursoSegundaOpcaoId = segunda,
            OfertaCursoListaDeEsperaId = segunda,
        });

    private Task<Guid> InscreverAsync(Guid processo, int pessoa, SituacaoInscricao situacao) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(processo, PersonasDeTeste.Candidatas[pessoa], situacao, Edicao: null));

    private sealed class ConsultasFeitas : DbCommandInterceptor
    {
        public List<string> Textos { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Textos.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
