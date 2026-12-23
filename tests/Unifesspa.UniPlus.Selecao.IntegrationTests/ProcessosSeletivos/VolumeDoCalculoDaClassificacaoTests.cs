namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Diagnostics;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Xunit.Abstractions;

/// <summary>Os tempos, a memória e o tamanho das tabelas só são informados: variam com a máquina e não reprovam o teste.</summary>
[Trait("Category", "Integration")]
[Trait("Categoria", "Medicao")]
public sealed class VolumeDoCalculoDaClassificacaoTests(ProcessoSeletivoDbFixture fixture, ITestOutputHelper saida) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [MedicaoDoCalculoFact(DisplayName = "O cálculo de 20 mil inscrições, com duas opções de curso cada uma, é gravado por inteiro e volta do banco igual")]
    public async Task Adicionar_VinteMilInscricoes_VoltaIgual()
    {
        CenarioDoCalculoDaClassificacao cenario = await CenarioDoCalculoDaClassificacao.CriarAsync(fixture);
        await using UniPlusDbContext gravacao = fixture.CreateDbContext();
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        Guid[] inscricoes = await cenario.InscreverEmMassaAsync(gravacao, ClassificacaoDeGrandeVolume.Inscricoes);
        ClassificacaoConcluida resultado = ClassificacaoDeGrandeVolume.Montar(inscricoes);

        InformarMemoria("antes do registro");
        CalculoDaClassificacao gravado = await MedirAsync("CalculoDaClassificacao.Registrar", () => Task.FromResult(cenario.Registrar(resultado)));
        await MedirAsync("Adicionar e SaveChanges", () => GravarAsync(gravacao, gravado));
        InformarMemoria("depois da gravação");
        CalculoDaClassificacao lido = await MedirAsync("Leitura de volta", () => CenarioDoCalculoDaClassificacao.LerAsync(leitura, gravado.Id));

        await ConferirTabelasAsync();
        ComparacaoDoCalculoGravado.ExigirIguais(lido, gravado);
    }

    private static Task<int> GravarAsync(UniPlusDbContext contexto, CalculoDaClassificacao calculo)
    {
        new CalculosDaClassificacaoRepository(contexto).Adicionar(calculo);
        return contexto.SaveChangesAsync();
    }

    private async Task<T> MedirAsync<T>(string operacao, Func<Task<T>> executar)
    {
        Stopwatch relogio = Stopwatch.StartNew();
        T valor = await executar();
        saida.WriteLine("{0}: {1} ms.", operacao, relogio.ElapsedMilliseconds);
        return valor;
    }

    // O pico é o do processo desde que começou: a diferença entre os três momentos é o que o cálculo acrescentou.
    private void InformarMemoria(string momento)
    {
        using Process processo = Process.GetCurrentProcess();
        saida.WriteLine("Memória {0}: {1} MB em uso, pico de {2} MB.", momento, processo.WorkingSet64 / 1_048_576, processo.PeakWorkingSet64 / 1_048_576);
    }

    private async Task ConferirTabelasAsync()
    {
        InformarMemoria("depois da leitura");
        long total = 0;
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        foreach (string tabela in CenarioDoCalculoDaClassificacao.Tabelas)
        {
            (long linhas, long bytes) = await MedirTabelaAsync(conexao, tabela);
            saida.WriteLine("{0}: {1} linhas, {2} kB com os índices.", tabela, linhas, bytes / 1024);
            linhas.Should().Be(ClassificacaoDeGrandeVolume.LinhasPorTabela[tabela], $"o cálculo grava essa quantidade em {tabela}");
            total += bytes;
        }

        saida.WriteLine("As oito tabelas: {0} kB com os índices.", total / 1024);
    }

    private static async Task<(long Linhas, long Bytes)> MedirTabelaAsync(NpgsqlConnection conexao, string tabela)
    {
        await using NpgsqlCommand comando = new($"SELECT count(*), pg_total_relation_size('selecao.{tabela}') FROM selecao.{tabela}", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        return (leitor.GetInt64(0), leitor.GetInt64(1));
    }
}
