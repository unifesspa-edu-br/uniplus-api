namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um banco com um documento do resultado em cada situação, o pronto com os arquivos, e um PDF gerado que nenhum documento usa. É gravado uma
/// vez para todos os testes da classe, que só tentam operações recusadas ou desfazem o que fizeram.
/// </summary>
public sealed class DocumentosDoResultadoGravadosDbFixture : IAsyncLifetime
{
    private readonly ProcessoSeletivoDbFixture _banco = new();

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(_banco);
        await using UniPlusDbContext contexto = _banco.CreateDbContext();
        Guid[] pessoas = await cenario.InscreverAsync(contexto, 6);
        CalculoDaClassificacao calculo = await DocumentosDoResultadoDeTeste.CalcularAsync(cenario, contexto, pessoas);
        // O que está em geração é de outro processo, porque uma lista não tem dois documentos que valem.
        CenarioDoCalculoDaClassificacao outro = await CenarioDoCalculoDaClassificacao.CriarAsync(_banco);
        CalculoDaClassificacao doOutro = await DocumentosDoResultadoDeTeste.CalcularAsync(outro, contexto, await outro.InscreverAsync(contexto, 6));
        await DocumentosDoResultadoDeTeste.GravarAsync(contexto, doOutro, 'c', SituacaoDoDocumentoDoResultado.EmGeracao);
        await DocumentosDoResultadoDeTeste.GravarAsync(contexto, calculo, 'd', SituacaoDoDocumentoDoResultado.Pronto, pessoas);
        await DocumentosDoResultadoDeTeste.GravarAsync(contexto, calculo, 'e', SituacaoDoDocumentoDoResultado.Falhou);
        await DocumentosDoResultadoDeTeste.GravarAsync(contexto, calculo, 'f', SituacaoDoDocumentoDoResultado.Descartado);
        contexto.Add(DocumentosDoResultadoDeTeste.Gravado(cenario.ProcessoId));
        await contexto.SaveChangesAsync();
    }

    public Task DisposeAsync() => _banco.DisposeAsync();

    internal async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        NpgsqlConnection conexao = new(_banco.ConnectionString);
        await conexao.OpenAsync();
        return conexao;
    }
}
