namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Bancas cujo cadastro tem um período de trabalho.</summary>
internal static class HorariosDeTrabalhoDeTeste
{
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade");

    /// <summary>Faz o repositório devolver as bancas dadas, cada uma com o período dela.</summary>
    internal static void Devolver(this ICadastroDaBancaRepository cadastros, params (Guid Banca, DateTimeOffset Inicio, DateTimeOffset Fim)[] periodos)
    {
        Dictionary<Guid, CadastroNaRevisao> lidos = periodos.ToDictionary(static periodo => periodo.Banca, static periodo =>
            new CadastroNaRevisao(ComPeriodo(periodo.Banca, periodo.Inicio, periodo.Fim), RevisaoDoRegistro.SemRegistro));
        cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(lidos);
    }

    internal static void DevolverComNomes(this ICadastroDaBancaRepository cadastros, params (Guid Banca, string Nome, DateTimeOffset Inicio, DateTimeOffset Fim)[] periodos)
    {
        Dictionary<Guid, CadastroNaRevisao> lidos = periodos.ToDictionary(static periodo => periodo.Banca, static periodo =>
            new CadastroNaRevisao(ComPeriodo(periodo.Banca, periodo.Inicio, periodo.Fim, periodo.Nome), RevisaoDoRegistro.SemRegistro));
        cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(lidos);
    }

    private static CadastroDaBanca ComPeriodo(Guid banca, DateTimeOffset inicio, DateTimeOffset fim, string nome = "Banca")
    {
        IdentidadeDaBanca identidade = IdentidadeDaBanca.Criar(banca, ChaveLocal.Criar("banca").Value!, LugarDaBanca.Fase);
        ((IParteDoProcesso)identidade).VincularProcesso(Guid.CreateVersion7());
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Alterar(new(nome, null, [new(1, inicio, fim)]), Autora, inicio);
        return cadastro;
    }
}
