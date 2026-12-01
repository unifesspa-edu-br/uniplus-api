namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

internal sealed class CenarioDoIsolamentoDoPreenchimento(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    public async Task<(List<string> Antes, List<string> Depois)> AlterarInscricaoAsync(Guid id)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.Repositorio(contexto);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        await _cenario.ExecutarAsync(InserirOutroFormulario, id);
        List<string> antes = await LinhasDaOutroFormularioAsync(id);
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("NOME_SOCIAL", "Fernanda")), SemGrupos(), []);
        inscricao.Salvar(preenchimento, Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao);
        await contexto.SaveChangesAsync();
        return (antes, await LinhasDaOutroFormularioAsync(id));
    }

    private Task<List<string>> LinhasDaOutroFormularioAsync(Guid id) => _cenario.ConsultarAsync(ConsultarOutroFormulario, id, static r => r.GetString(0));

    private const string InserirOutroFormulario = """
        INSERT INTO selecao.preenchimentos_do_formulario
            (id, inscricao_id, formulario_codigo, fase_chave, versao_configuracao_id, motivo, situacao, created_at)
        SELECT gen_random_uuid(), @id, 'OUTRO_FORMULARIO', fase_chave, versao_configuracao_id, 'FORMULARIO', 'RASCUNHO', now()
        FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id LIMIT 1;
        INSERT INTO selecao.grupos_da_inscricao (id, inscricao_id, preenchimento_id, grupo_codigo, membro_id, ordem)
        SELECT gen_random_uuid(), @id, id, 'OUTRO_GRUPO', 'pessoa-1', 0 FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND formulario_codigo = 'OUTRO_FORMULARIO';
        INSERT INTO selecao.respostas_da_inscricao (id, inscricao_id, preenchimento_id, codigo_do_dado, origem, tipo, valor_texto)
        SELECT gen_random_uuid(), @id, id, 'OUTRO_DADO', 'INFORMADA', 'TEXTO', 'resposta' FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND formulario_codigo = 'OUTRO_FORMULARIO';
        INSERT INTO selecao.respostas_da_inscricao (id, inscricao_id, preenchimento_id, ocorrencia_id, codigo_do_dado, origem, tipo, valor_texto)
        SELECT gen_random_uuid(), @id, preenchimento_id, id, 'DADO_DA_PESSOA', 'INFORMADA', 'TEXTO', 'resposta da pessoa' FROM selecao.grupos_da_inscricao WHERE inscricao_id = @id AND grupo_codigo = 'OUTRO_GRUPO';
        INSERT INTO selecao.enderecos_da_inscricao (id, inscricao_id, preenchimento_id, codigo_do_dado, origem, logradouro)
        SELECT gen_random_uuid(), @id, id, 'OUTRO_ENDERECO', 'INFORMADA', 'Rua das Flores' FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND formulario_codigo = 'OUTRO_FORMULARIO';
        INSERT INTO selecao.aceites_da_inscricao (id, inscricao_id, preenchimento_id, ordem, termo_codigo, versao_id, hash_versao)
        SELECT gen_random_uuid(), @id, id, 0, 'OUTRO_TERMO', gen_random_uuid(), 'hash' FROM selecao.preenchimentos_do_formulario WHERE inscricao_id = @id AND formulario_codigo = 'OUTRO_FORMULARIO';
        """;

    private const string ConsultarOutroFormulario = """
        SELECT to_jsonb(p)::text FROM selecao.preenchimentos_do_formulario p WHERE p.inscricao_id = @id AND p.formulario_codigo = 'OUTRO_FORMULARIO'
        UNION ALL SELECT to_jsonb(r)::text FROM selecao.respostas_da_inscricao r JOIN selecao.preenchimentos_do_formulario p ON p.id = r.preenchimento_id WHERE p.inscricao_id = @id AND p.formulario_codigo = 'OUTRO_FORMULARIO'
        UNION ALL SELECT to_jsonb(e)::text FROM selecao.enderecos_da_inscricao e JOIN selecao.preenchimentos_do_formulario p ON p.id = e.preenchimento_id WHERE p.inscricao_id = @id AND p.formulario_codigo = 'OUTRO_FORMULARIO'
        UNION ALL SELECT to_jsonb(g)::text FROM selecao.grupos_da_inscricao g JOIN selecao.preenchimentos_do_formulario p ON p.id = g.preenchimento_id WHERE p.inscricao_id = @id AND p.formulario_codigo = 'OUTRO_FORMULARIO'
        UNION ALL SELECT to_jsonb(a)::text FROM selecao.aceites_da_inscricao a JOIN selecao.preenchimentos_do_formulario p ON p.id = a.preenchimento_id WHERE p.inscricao_id = @id AND p.formulario_codigo = 'OUTRO_FORMULARIO'
        """;
}
