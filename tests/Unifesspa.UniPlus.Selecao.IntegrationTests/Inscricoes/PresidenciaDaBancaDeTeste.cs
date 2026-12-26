namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Quem preside a primeira banca do processo e abre, pela API, qualquer cadastro dela, sem precisar assumi-lo.</summary>
internal sealed class PresidenciaDaBancaDeTeste
{
    private readonly ConsultaDosConvocadosPelaRotaDeTeste _pessoa;

    private PresidenciaDaBancaDeTeste(ConsultaDosConvocadosPelaRotaDeTeste pessoa) => _pessoa = pessoa;

    /// <summary>Designa a presidência e liga o encaminhamento automático, antes da convocação.</summary>
    internal static async Task<PresidenciaDaBancaDeTeste> DesignarAsync(CascadingFixture fixture, ProcessoSeletivo processo)
    {
        ConsultaDosConvocadosPelaRotaDeTeste pessoa = new(fixture, new(fixture, processo));
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, pessoa.Conta, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.AvaliacoesAvaliar.Codigo, PermissaoSelecao.AvaliacoesConduzir.Codigo, PermissaoSelecao.AvaliacoesConsultar.Codigo);
        await pessoa.Convocados.DesignarAsync(pessoa.Convocados.Bancas[0], new(TestAuthHandler.DefaultIssuer, pessoa.Conta));
        await pessoa.Convocados.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        return new(pessoa);
    }

    /// <summary>O cadastro da convocação, como a banca o recebe.</summary>
    internal async Task<JsonElement> AbrirCadastroAsync(Guid convocacao)
    {
        using HttpResponseMessage resposta = await _pessoa.ObterAsync(await RotaDoCadastroAsync(convocacao));
        return await ConsultaDosConvocadosPelaRotaDeTeste.CorpoAsync(resposta);
    }

    /// <summary>Pede o acesso a um arquivo pelo cadastro da convocação.</summary>
    internal async Task<HttpResponseMessage> AbrirArquivoAsync(Guid convocacao, Guid arquivo) =>
        await _pessoa.ObterAsync($"{await RotaDoCadastroAsync(convocacao)}/arquivos/{arquivo}/acesso");

    private async Task<string> RotaDoCadastroAsync(Guid convocacao)
    {
        ConvocadosParaAsBancasDeTeste bancas = _pessoa.Convocados;
        Guid encaminhamento = (await bancas.AguardarEncaminhamentosAsync(convocacao)).Single().Id;
        Guid cadastro = await bancas.NoBancoAsync(db => db.AvaliacoesDaConvocacao
            .Where(a => a.EncaminhamentoId == encaminhamento).Select(static a => a.Id).SingleAsync());
        string resumo = await bancas.RotaDoResumoAsync(convocacao, bancas.Bancas[0]);
        return resumo.Replace("resumo-das-avaliacoes", $"avaliacoes/{cadastro}", StringComparison.Ordinal);
    }
}
