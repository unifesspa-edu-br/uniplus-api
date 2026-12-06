namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class GravacaoDeDoisFormulariosTests(InscricaoDbFixture fixture)
{
    private const string Segundo = "COMPLEMENTO_DA_INSCRICAO";
    private const string Campo = "CAMPO_DO_COMPLEMENTO";
    private readonly CenarioDeInscricaoPublicada _publicado = new(fixture);
    private readonly CenarioDaInscricaoGravada _gravado = new(fixture);

    [Fact(DisplayName = "Regravar o segundo formulário conserva as linhas do primeiro e os aceites de mesma ordem")]
    public async Task Regravar_SegundoFormulario_ConservaAsLinhasDoPrimeiro()
    {
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Regravar_SegundoFormulario_ConservaAsLinhasDoPrimeiro), (Segundo, Campo));
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement("primeira resposta") });
        pedido = PrepararTermos(processo, pedido);
        InscricaoDto primeira = await PublicarESalvarAsync(processo, pedido);
        List<string> antes = await LinhasDoPrimeiroAsync(primeira.Id);
        await ConferirVinculosAsync(primeira.Id);
        InscricaoDto segunda = await SalvarAsync(processo.Id, pedido with { Respostas = new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement("resposta alterada") } }, primeira.ETag);
        antes.Should().NotBeEmpty();
        (await LinhasDoPrimeiroAsync(primeira.Id)).Should().BeEquivalentTo(antes);
        segunda.Formulario.Respostas.Where(static r => r.Key != Campo).ToDictionary(static r => r.Key, static r => r.Value.GetRawText()).Should().BeEquivalentTo(primeira.Formulario.Respostas.Where(static r => r.Key != Campo).ToDictionary(static r => r.Key, static r => r.Value.GetRawText()));
        segunda.Formulario.Respostas[Campo].GetString().Should().Be("resposta alterada");
        await ConferirVinculosAsync(primeira.Id);
    }

    private static InscricaoRequest PrepararTermos(ProcessoSeletivo processo, InscricaoRequest pedido)
    {
        string primeiro = FormulariosDoProcessoDeTeste.Inscricao;
        processo.DefinirTermosDoFormulario(FormulariosDoProcessoDeTeste.Codigo(primeiro),
            [ExemploDeProcessoSeletivoEntrada.Termo("TERMO_UM", 0), ExemploDeProcessoSeletivoEntrada.Termo("TERMO_DOIS", 1)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(FormulariosDoProcessoDeTeste.Codigo(Segundo),
            [ExemploDeProcessoSeletivoEntrada.Termo("TERMO_TRES", 0), ExemploDeProcessoSeletivoEntrada.Termo("TERMO_QUATRO", 1)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio).IsSuccess.Should().BeTrue();
        return pedido with
        {
            Aceites = [.. processo.TermosExigidos.Select(t => new AceiteDeTermoInput(
            processo.Formularios.Single(f => f.Id == t.FormularioId).Codigo.Valor, t.Codigo, t.VersaoId, t.HashVersao))]
        };
    }

    private async Task<InscricaoDto> PublicarESalvarAsync(ProcessoSeletivo processo, InscricaoRequest pedido)
    {
        await using UniPlusDbContext db = _publicado.CriarDbContext();
        (Guid id, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _publicado.IniciarComoFernandaAsync(db, id);
        return await SalvarAsync(id, pedido, etag);
    }

    private async Task<InscricaoDto> SalvarAsync(Guid processo, InscricaoRequest pedido, string etag)
    {
        await using UniPlusDbContext db = _publicado.CriarDbContext();
        Result<InscricaoDto> resultado = await _publicado.SalvarAsync(db, processo, pedido, etag);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message ?? string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        return resultado.Value!;
    }

    private Task<List<string>> LinhasDoPrimeiroAsync(Guid id) => _gravado.ConsultarAsync("""
        SELECT to_jsonb(r)::text FROM selecao.respostas_da_inscricao r
        JOIN selecao.preenchimentos_do_formulario p ON p.id = r.preenchimento_id
        WHERE r.inscricao_id = @id AND p.formulario_codigo = 'INSCRICAO'
        UNION ALL SELECT to_jsonb(e)::text FROM selecao.enderecos_da_inscricao e
        JOIN selecao.preenchimentos_do_formulario p ON p.id = e.preenchimento_id
        WHERE e.inscricao_id = @id AND p.formulario_codigo = 'INSCRICAO'
        UNION ALL SELECT to_jsonb(g)::text FROM selecao.grupos_da_inscricao g
        JOIN selecao.preenchimentos_do_formulario p ON p.id = g.preenchimento_id
        WHERE g.inscricao_id = @id AND p.formulario_codigo = 'INSCRICAO'
        UNION ALL SELECT to_jsonb(a)::text FROM selecao.aceites_da_inscricao a
        JOIN selecao.preenchimentos_do_formulario p ON p.id = a.preenchimento_id
        WHERE a.inscricao_id = @id AND p.formulario_codigo = 'INSCRICAO'
        ORDER BY 1
        """, id, static r => r.GetString(0));

    private async Task ConferirVinculosAsync(Guid id)
    {
        List<(string Tipo, string Codigo, string Formulario, int Ordem)> linhas = await _gravado.ConsultarAsync("""
            SELECT 'resposta', r.codigo_do_dado, p.formulario_codigo, -1 FROM selecao.respostas_da_inscricao r JOIN selecao.preenchimentos_do_formulario p ON p.id = r.preenchimento_id WHERE r.inscricao_id = @id
            UNION ALL SELECT 'endereco', e.codigo_do_dado, p.formulario_codigo, -1 FROM selecao.enderecos_da_inscricao e JOIN selecao.preenchimentos_do_formulario p ON p.id = e.preenchimento_id WHERE e.inscricao_id = @id
            UNION ALL SELECT 'pessoa', g.grupo_codigo, p.formulario_codigo, -1 FROM selecao.grupos_da_inscricao g JOIN selecao.preenchimentos_do_formulario p ON p.id = g.preenchimento_id WHERE g.inscricao_id = @id
            UNION ALL SELECT 'aceite', a.termo_codigo, p.formulario_codigo, a.ordem FROM selecao.aceites_da_inscricao a JOIN selecao.preenchimentos_do_formulario p ON p.id = a.preenchimento_id WHERE a.inscricao_id = @id
            """, id, static r => (r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt32(3)));
        linhas.Should().Contain(x => x.Tipo == "resposta" && x.Codigo == Campo && x.Formulario == Segundo);
        linhas.Should().Contain(x => x.Tipo == "endereco" && x.Formulario == FormulariosDoProcessoDeTeste.Inscricao);
        linhas.Should().Contain(x => x.Tipo == "pessoa" && x.Formulario == FormulariosDoProcessoDeTeste.Inscricao);
        linhas.Where(x => x.Tipo == "aceite" && x.Ordem == 1).Select(x => x.Formulario).Should().BeEquivalentTo([FormulariosDoProcessoDeTeste.Inscricao, Segundo]);
        linhas.Where(x => x.Tipo != "aceite" && x.Codigo != Campo).Should().OnlyContain(x => x.Formulario == FormulariosDoProcessoDeTeste.Inscricao);
        linhas.Where(x => x.Tipo == "aceite").Select(x => (x.Codigo, x.Formulario, x.Ordem)).Should().BeEquivalentTo(
            [("TERMO_UM", FormulariosDoProcessoDeTeste.Inscricao, 0), ("TERMO_DOIS", FormulariosDoProcessoDeTeste.Inscricao, 1),
             ("TERMO_TRES", Segundo, 0), ("TERMO_QUATRO", Segundo, 1)]);
    }
}
