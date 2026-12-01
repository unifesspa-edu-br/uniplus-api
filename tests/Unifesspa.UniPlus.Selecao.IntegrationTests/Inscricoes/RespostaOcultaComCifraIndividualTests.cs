namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RespostaOcultaComCifraIndividualTests(InscricaoDbFixture fixture)
{
    private const string Invalida = "IDENTIDADE_GENERO";
    private const string Valida = "ORIENTACAO_SEXUAL";
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact]
    public async Task Salvar_SensiveisOcultosComValorInvalidoEValido_RemoveInvalidoEPreservaCifra()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Salvar(inscricao, Pedido(valido: true));
        inscricao.Formulario.DefinicoesDasRespostas[Invalida].CifraIndividual.Should().BeTrue();
        inscricao.Formulario.DefinicoesDasRespostas[Valida].CifraIndividual.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        Dictionary<string, byte[]> antes = await CifrasAsync(inscricao.Id);
        antes.Should().ContainKeys(Invalida, Valida);
        await SalvarNoBancoAsync(inscricao.Id);
        Dictionary<string, byte[]> depois = await CifrasAsync(inscricao.Id);
        depois.Should().NotContainKey(Invalida);
        depois.Should().ContainKey(Valida).WhoseValue.Should().Equal(antes[Valida]);
    }

    private static PreenchimentoDoCandidato Pedido(bool valido)
    {
        Dictionary<string, JsonElement> respostas = Respostas((Invalida, valido ? (object)"PESSOA_NAO_BINARIA" : 42), (Valida, "BISSEXUAL"));
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas, SemGrupos(), []);
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Itens = [new AvaliacaoItem(Invalida, "PAGINA", Ternario.Falso, Ternario.Falso, []),
                new AvaliacaoItem(Valida, "PAGINA", Ternario.Falso, Ternario.Falso, [])],
        };
        return preenchimento.ComAvaliacao(avaliacao);
    }

    private static void Salvar(Inscricao inscricao, PreenchimentoDoCandidato pedido)
    {
        Result resultado = inscricao.Salvar(pedido, Admitidas, PrecondicaoDe(inscricao));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private async Task SalvarNoBancoAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.Repositorio(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        Salvar(inscricao, Pedido(valido: false));
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    private async Task<Dictionary<string, byte[]>> CifrasAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        List<RespostaDaInscricaoRecord> linhas = await db.Set<RespostaDaInscricaoRecord>().AsNoTracking()
            .Where(r => r.InscricaoId == id && (r.DadoCodigo == Invalida || r.DadoCodigo == Valida))
            .ToListAsync();
        linhas.Should().OnlyContain(static r => r.ValorCifrado != null);
        linhas.Should().OnlyContain(static r => r.ValorSimOuNao == null && r.ValorNumero == null && r.ValorCodigo == null
            && r.ValorRotulo == null && r.ValorTexto == null && r.ValorData == null);
        return linhas.ToDictionary(static r => r.DadoCodigo, static r => r.ValorCifrado!, StringComparer.Ordinal);
    }
}
