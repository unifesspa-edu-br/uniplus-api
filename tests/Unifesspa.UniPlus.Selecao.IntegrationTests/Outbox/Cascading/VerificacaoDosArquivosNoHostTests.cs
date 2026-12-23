namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

/// <summary>
/// A verificação dos arquivos do candidato no pipeline real do Wolverine: o resultado chega pelo barramento e a
/// reconciliação em duas réplicas republica o pedido uma vez só.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class VerificacaoDosArquivosNoHostTests
{
    private readonly CascadingFixture _fixture;

    public VerificacaoDosArquivosNoHostTests(CascadingFixture fixture) => _fixture = fixture;

    private async Task<Guid> SemearEmVerificacaoAsync(DateTimeOffset publicadoEm)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider sp = scope.ServiceProvider;
        IInscricaoRepository inscricoes = sp.GetRequiredService<IInscricaoRepository>();
        IDocumentoDaInscricaoRepository documentos = sp.GetRequiredService<IDocumentoDaInscricaoRepository>();
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await inscricoes.AdicionarAsync(inscricao);

        Guid preenchimentoId = sp.GetRequiredService<UniPlusDbContext>().PreenchimentosDoFormulario.Local.Single(p => p.InscricaoId == inscricao.Id).Id;
        (ApresentacaoDeDocumento apresentacao, ArquivoDaApresentacao arquivo) = CriarArquivo(inscricao.Id, preenchimentoId, publicadoEm);
        await documentos.AdicionarApresentacaoAsync(apresentacao);
        await documentos.AdicionarArquivoAsync(arquivo);
        await sp.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        return arquivo.Id;
    }

    private static (ApresentacaoDeDocumento, ArquivoDaApresentacao) CriarArquivo(Guid inscricaoId, Guid preenchimentoId, DateTimeOffset publicadoEm)
    {
        DocumentoExigido laudo = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, [])).Construir();
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, laudo, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricaoId, laudo, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", new RelogioFixo(publicadoEm)).IsSuccess.Should().BeTrue();
        return (apresentacao, arquivo);
    }

    private async Task<ArquivoDaApresentacao> LerAsync(Guid id)
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>()
            .ArquivosDaApresentacao.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    private static async Task AguardarAsync(Func<Task<bool>> condicao)
    {
        DateTime fim = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < fim)
        {
            if (await condicao())
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }
    }

    [Fact(DisplayName = "O resultado do verificador chega pelo barramento e o arquivo termina verificado")]
    public async Task Resultado_PeloBarramento_RegistraOVeredicto()
    {
        Guid id = await SemearEmVerificacaoAsync(DateTimeOffset.UtcNow);
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();

        // O handler é preso à fila de resultados: o resultado entra por ela, como o verificador o publica, e a
        // invocação local, que não passa por fila, não encontra handler.
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().EndpointFor(FilasDaVerificacao.Resultados).SendAsync(
            new ResultadoDaVerificacaoDeArquivo(id, VeredictoDaVerificacao.Verificado, MotivoDaRecusa.NaoSeAplica, new string('c', 64), 1024, FormatoDoArquivo.Pdf));

        await AguardarAsync(async () => (await LerAsync(id)).Situacao == SituacaoDoArquivoDoCandidato.Verificado);

        ArquivoDaApresentacao arquivo = await LerAsync(id);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        arquivo.HashSha256.Should().Be(new string('c', 64));
    }

    [Fact(DisplayName = "Duas réplicas na reconciliação: o pedido vencido é republicado uma vez só")]
    public async Task Reconciliacao_EmDuasReplicas_RepublicaUmaVez()
    {
        DateTimeOffset vencido = DateTimeOffset.UtcNow.AddHours(-2);
        await AdiarAsPublicacoesDosOutrosAsync();
        Guid id = await SemearEmVerificacaoAsync(vencido);

        int[] republicados = await Task.WhenAll(Replica(), Replica());

        republicados.Sum().Should().Be(1);
        ArquivoDaApresentacao arquivo = await LerAsync(id);
        arquivo.ProximaPublicacaoEm.Should().BeAfter(DateTimeOffset.UtcNow);
        (await Replica()).Should().Be(0, "a publicação nova reinicia o prazo");
    }

    // O banco é comum aos testes e a contagem é de tudo o que venceu: o que outro teste deixou em verificação fica para depois.
    private async Task AdiarAsPublicacoesDosOutrosAsync()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        DateTimeOffset depois = DateTimeOffset.UtcNow.AddDays(1);
        await scope.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<ArquivoDaApresentacao>()
            .Where(a => a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao)
            .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.ProximaPublicacaoEm, depois));
    }

    private async Task<int> Replica()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        Result<int> resultado = await scope.ServiceProvider.GetRequiredService<Unifesspa.UniPlus.Application.Abstractions.Messaging.ICommandBus>()
            .Send(new ReconciliarVerificacaoDosArquivosCommand());
        return resultado.Value;
    }
}
