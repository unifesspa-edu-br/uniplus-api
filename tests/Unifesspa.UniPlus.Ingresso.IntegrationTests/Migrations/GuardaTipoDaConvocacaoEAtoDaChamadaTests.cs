namespace Unifesspa.UniPlus.Ingresso.IntegrationTests.Migrations;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class GuardaTipoDaConvocacaoEAtoDaChamadaTests : IAsyncLifetime, IDisposable
{
    private const string ChamadaEConvocacaoAnteriores = """
        INSERT INTO ingresso.chamadas (id, processo_seletivo_id, fase_chave, versao_configuracao_id, numero, status,
            data_publicacao, inicio_do_envio, fim_do_envio, created_at, is_deleted)
        VALUES ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'habilitacao',
                '20000000-0000-0000-0000-000000000001', 1, 'AGENDADA', '2026-01-15 09:30:00+00',
                '2026-01-16 09:30:00+00', '2026-01-20 09:30:00+00', '2026-01-15 09:30:00+00', false);
        INSERT INTO ingresso.convocacoes (id, chamada_id, inscricao_id, oferta_curso_origem_id, protocolo, status, posicao,
            oferta_curso_codigo, oferta_curso_nome, oferta_curso_grau, oferta_unidade_ofertante_nome,
            oferta_cidade_do_local, oferta_regime_de_turno, oferta_turnos, modalidade_codigo, modalidade_nome, created_at, is_deleted)
        VALUES ('40000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000001',
                '50000000-0000-0000-0000-000000000001', '60000000-0000-0000-0000-000000000001', 'PROTOCOLO-DE-TESTE',
                'PENDENTE', 1, 'ENGENHARIA_CIVIL_MARABA', 'Engenharia Civil', 'Bacharelado', 'Unidade de Marabá',
                'Marabá', 'REGULAR', ARRAY['MATUTINO'], 'GERAL', 'Ampla concorrência', '2026-01-15 09:30:00+00', false);
        """;

    private readonly BancoParadoNaMigrationAnterior _banco = new("GuardaTipoDaConvocacaoEAtoDaChamada");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "A convocação já gravada é de vaga, a chamada antiga fica sem ato e o tipo perde o valor padrão")]
    public async Task Migration_ComConvocacaoGravada_PreencheOTipoERetiraOPadrao()
    {
        await _banco.ExecutarSqlAsync(ChamadaEConvocacaoAnteriores);

        await _banco.Migrador.MigrateAsync(_banco.Atual);

        (await _banco.ContarAsync("SELECT count(*) FROM ingresso.convocacoes WHERE tipo = 'VAGA'")).Should().Be(1);
        (await _banco.ContarAsync("SELECT count(*) FROM ingresso.chamadas WHERE ato_da_classificacao_id IS NULL")).Should().Be(1);
        (await _banco.ContarAsync(
            "SELECT count(*) FROM information_schema.columns WHERE table_schema = 'ingresso' "
            + "AND table_name = 'convocacoes' AND column_name = 'tipo' AND column_default IS NULL")).Should().Be(1);
    }
}
