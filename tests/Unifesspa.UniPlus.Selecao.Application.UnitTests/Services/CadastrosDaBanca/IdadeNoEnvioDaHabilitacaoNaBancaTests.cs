namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>A banca analisa os documentos da idade do primeiro envio da habilitação, ainda que a pessoa faça aniversário depois dele.</summary>
public sealed class IdadeNoEnvioDaHabilitacaoNaBancaTests
{
    private static readonly DateTimeOffset NaVespera = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O novo envio feito depois do aniversário não muda a idade que a banca vê nos documentos e nos itens de conferência")]
    public async Task NovoEnvioDepoisDoAniversario_MantemAIdade()
    {
        CadastroALer cadastro = await ConvocarAsync();
        Enviar(cadastro, NaVespera);
        Enviar(cadastro, NaVespera.AddDays(40));

        (await IdadeMostradaAsync(cadastro)).Should().Be("17");
        DadoResolvido citado = await IdadeCitadaAsync(cadastro);
        (citado.Estado, citado.Valor!.Value.GetInt32()).Should().Be((EstadoDado.Resolvido, 17));
    }

    [Fact(DisplayName = "Cada convocação usa o dia do envio feito nela")]
    public async Task CadaConvocacao_ODiaDoProprioEnvio()
    {
        CadastroALer primeira = await ConvocarAsync();
        CadastroALer segunda = await _cenario.ConvocarAsync(primeira.Cadastro.Versao.VersaoConfiguracaoId);
        Enviar(primeira, NaVespera);
        Enviar(segunda, NaVespera.AddDays(1));

        (await IdadeCitadaAsync(primeira)).Valor!.Value.GetInt32().Should().Be(17);
        (await IdadeCitadaAsync(segunda)).Valor!.Value.GetInt32().Should().Be(18);
    }

    [Fact(DisplayName = "Sem envio na convocação, a idade fica indeterminada para a banca; com o envio, passa a ser a do dia dele")]
    public async Task SemEnvioNaConvocacao_Indeterminado()
    {
        CadastroALer cadastro = await ConvocarAsync();
        (await IdadeCitadaAsync(cadastro)).Estado.Should().Be(EstadoDado.Indeterminado);

        Enviar(cadastro, NaVespera);

        (await IdadeCitadaAsync(cadastro)).Valor!.Value.GetInt32().Should().Be(17);
    }

    // Faz 18 anos no dia seguinte ao primeiro envio.
    private Task<CadastroALer> ConvocarAsync()
    {
        _cenario.Processo.Responder(Nascimento, "2009-02-02");
        return _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa],
            Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (IdadeNaHabilitacao, 17))));
    }

    private void Enviar(CadastroALer cadastro, DateTimeOffset em)
    {
        _cenario.ProximoEnvio = em;
        _cenario.EnviarHabilitacao(cadastro);
    }

    private async Task<string?> IdadeMostradaAsync(CadastroALer cadastro) =>
        (await _cenario.ListarCalculadosAsync(cadastro)).Single().Itens.Single(static item => item.DadoCodigo == IdadeNaHabilitacao).Valor!.Value.GetString();

    private async Task<DadoResolvido> IdadeCitadaAsync(CadastroALer cadastro)
    {
        Result<IReadOnlyDictionary<string, DadoResolvido>> resolvidos = await _cenario.ResolverDadosAsync(cadastro, IdadeNaHabilitacao);
        return resolvidos.Value![IdadeNaHabilitacao];
    }
}
