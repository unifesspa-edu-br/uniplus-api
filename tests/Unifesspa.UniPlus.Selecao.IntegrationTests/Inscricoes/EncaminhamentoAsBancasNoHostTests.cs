namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>
/// O encaminhamento às bancas no host real: pedidos simultâneos, a banca que fica pronta depois do envio e a conferência de quem espera.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EncaminhamentoAsBancasNoHostTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Duas pessoas ao mesmo tempo vão uma a cada banca, e cada uma ganha o seu cadastro")]
    public async Task Encaminhar_DuasPessoasAoMesmoTempo_UmaEmCadaBanca()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(Encaminhar_DuasPessoasAoMesmoTempo_UmaEmCadaBanca));
        Guid[] convocacoes = await EncaminharJuntasAsync(cenario, await cenario.ConvocarAsync(2));

        List<EncaminhamentoDaConvocacao> gravados = await cenario.EncaminhamentosAsync(convocacoes);

        gravados.Select(static e => e.ConvocacaoId).Should().BeEquivalentTo(convocacoes);
        gravados.Select(static e => e.BancaId).Should().Equal(cenario.Bancas);
        Guid[] encaminhamentos = [.. gravados.Select(static e => e.Id)];
        (await cenario.NoBancoAsync(db => db.AvaliacoesDaConvocacao.CountAsync(a => encaminhamentos.Contains(a.EncaminhamentoId)))).Should().Be(2);
    }

    [Fact(DisplayName = "Dez bancas de heteroidentificação em modo automático dividem por igual as pessoas que enviam ao mesmo tempo")]
    public async Task Encaminhar_DezBancasDaMesmaAnalise_DividemPorIgual()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(Encaminhar_DezBancasDaMesmaAnalise_DividemPorIgual), quantasBancas: 10);
        List<EnvioAConferir> convocados = await cenario.ConvocarAsync(95);

        foreach (EnvioAConferir[] juntos in convocados.Chunk(10)) await EncaminharJuntasAsync(cenario, juntos);

        List<EncaminhamentoDaConvocacao> gravados = await cenario.EncaminhamentosAsync([.. convocados.Select(static convocado => convocado.ConvocacaoId)]);
        gravados.Select(static e => e.ConvocacaoId).Should().BeEquivalentTo(convocados.Select(static convocado => convocado.ConvocacaoId));
        cenario.Bancas.Should().HaveCount(10);
        cenario.Bancas.Select(banca => gravados.Count(e => e.BancaId == banca)).Should().Equal(10, 10, 10, 10, 10, 9, 9, 9, 9, 9);
    }

    [Fact(DisplayName = "A banca que fica pronta depois recebe as próximas pessoas até igualar a outra")]
    public async Task Encaminhar_SegundaBancaProntaDepois_RecebeAteIgualar()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nameof(Encaminhar_SegundaBancaProntaDepois_RecebeAteIgualar));
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await cenario.DesignarAsync(cenario.Bancas[0]);
        List<EnvioAConferir> convocados = await cenario.ConvocarAsync(6);

        Guid[] comUmaPronta = await BancasQueReceberamAsync(cenario, convocados[..2]);
        await cenario.DesignarAsync(cenario.Bancas[1]);
        Guid[] comAsDuas = await BancasQueReceberamAsync(cenario, convocados[2..]);

        comUmaPronta.Should().Equal(cenario.Bancas[0], cenario.Bancas[0]);
        comAsDuas.Should().Equal(cenario.Bancas[1], cenario.Bancas[1], cenario.Bancas[0], cenario.Bancas[1]);
    }

    [Fact(DisplayName = "A mesma pessoa pedida duas vezes ao mesmo tempo vai a uma banca só")]
    public async Task Encaminhar_MesmaPessoaAoMesmoTempo_VaiUmaVez()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(Encaminhar_MesmaPessoaAoMesmoTempo_VaiUmaVez));
        EnvioAConferir pessoa = (await cenario.ConvocarAsync(1)).Single();

        await EncaminharJuntasAsync(cenario, [pessoa, pessoa]);

        (await cenario.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "Quem enviou antes de haver banca pronta espera, e a conferência o encaminha quando uma fica pronta")]
    public async Task Conferir_BancaProntaDepoisDoEnvio_EncaminhaQuemEsperava()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nameof(Conferir_BancaProntaDepoisDoEnvio_EncaminhaQuemEsperava));
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        List<EnvioAConferir> convocados = await cenario.ConvocarAsync(3);
        Guid rascunho = (await cenario.ConvocarAsync(1, SituacaoDoPreenchimento.Rascunho)).Single().ConvocacaoId;
        Guid[] convocacoes = await EncaminharJuntasAsync(cenario, convocados);
        await cenario.ConferirPendentesAsync();
        (await cenario.EncaminhamentosAsync(convocacoes)).Should().BeEmpty("nenhuma banca está pronta");

        await cenario.DesignarAsync(cenario.Bancas[1]);
        await cenario.ConferirPendentesAsync();

        (await cenario.AguardarEncaminhamentosAsync(convocacoes)).Should().HaveCount(3).And.OnlyContain(e => e.BancaId == cenario.Bancas[1]);
        (await cenario.EncaminhamentosAsync(rascunho)).Should().BeEmpty("quem não enviou não vai à banca");
    }

    [Fact(DisplayName = "Cadastrar outra banca não muda a banca de quem já foi encaminhado, e a nova recebe quem ainda esperava")]
    public async Task Conferir_BancaCadastradaDepois_MantemQuemJaTemBanca()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(Conferir_BancaCadastradaDepois_MantemQuemJaTemBanca));
        List<EnvioAConferir> convocados = await cenario.ConvocarAsync(5);
        Guid[] antes = await BancasQueReceberamAsync(cenario, convocados[..4]);

        Guid cadastrada = await cenario.CadastrarBancaAsync();
        await cenario.DesignarAsync(cadastrada);
        foreach (EnvioAConferir encaminhado in convocados[..4]) await cenario.EncaminharAsync(encaminhado);
        await cenario.ConferirPendentesAsync();

        List<EncaminhamentoDaConvocacao> gravados = await cenario.AguardarEncaminhamentosAsync([.. convocados.Select(static c => c.ConvocacaoId)]);
        gravados.Select(static e => e.ConvocacaoId).Should().Equal(convocados.Select(static c => c.ConvocacaoId));
        gravados.Select(static e => e.BancaId).Should().Equal([.. antes, cadastrada]);
    }

    [Fact(DisplayName = "Sem modo definido ninguém vai à banca pronta; quando a unidade define o automático, a conferência encaminha quem esperava")]
    public async Task Conferir_ModoDefinidoDepoisDoEnvio_EncaminhaQuemEsperava()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nameof(Conferir_ModoDefinidoDepoisDoEnvio_EncaminhaQuemEsperava));
        foreach (Guid banca in cenario.Bancas) await cenario.DesignarAsync(banca);
        Guid[] convocacoes = await EncaminharJuntasAsync(cenario, await cenario.ConvocarAsync(2));
        await cenario.ConferirPendentesAsync();
        (await cenario.EncaminhamentosAsync(convocacoes)).Should().BeEmpty("a unidade ainda não definiu o modo");

        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        await cenario.ConferirPendentesAsync();

        (await cenario.AguardarEncaminhamentosAsync(convocacoes)).Select(static e => e.BancaId).Should().BeEquivalentTo(cenario.Bancas);
    }

    [Fact(DisplayName = "O formulário obrigatório que a retificação acrescenta depois da chamada não muda a conclusão de quem já foi convocado")]
    public async Task Encaminhar_RetificacaoDepoisDaChamada_ValeAVersaoDaChamada()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(Encaminhar_RetificacaoDepoisDaChamada_ValeAVersaoDaChamada));
        EnvioAConferir pessoa = (await cenario.ConvocarAsync(1)).Single();

        await cenario.RetificarComOutroObrigatorioAsync();
        await cenario.EncaminharAsync(pessoa);

        (await cenario.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "A banca que a retificação inclui depois da chamada recebe só os convocados das chamadas seguintes")]
    public async Task Encaminhar_BancaIncluidaDepoisDaChamada_RecebeSoDasChamadasSeguintes()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(Encaminhar_BancaIncluidaDepoisDaChamada_RecebeSoDasChamadasSeguintes));
        List<EnvioAConferir> daAnterior = await cenario.ConvocarAsync(3);

        Guid incluida = await cenario.RetificarComMaisUmaBancaAsync();
        await cenario.DesignarAsync(incluida);
        List<EnvioAConferir> daSeguinte = await cenario.ConvocarAsync(3);

        (await BancasQueReceberamAsync(cenario, daAnterior)).Should().Equal(cenario.Bancas[0], cenario.Bancas[1], cenario.Bancas[0]);
        (await BancasQueReceberamAsync(cenario, daSeguinte)).Should().Equal(cenario.Bancas[0], cenario.Bancas[1], incluida);
    }

    [Fact(DisplayName = "As convocações a conferir saem em ordem de identificador, uma vez cada e a partir da posição pedida, sem as que não enviaram")]
    public async Task ListarEnviosAConferir_Paginas_NaOrdemDoIdentificador()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nameof(ListarEnviosAConferir_Paginas_NaOrdemDoIdentificador));
        List<EnvioAConferir> enviados = await cenario.ConvocarAsync(3);
        await cenario.ConvocarAsync(1, SituacaoDoPreenchimento.Rascunho);
        EnvioAConferir[] naOrdem = [.. enviados.OrderBy(static envio => envio.ConvocacaoId.ToString("N"), StringComparer.Ordinal)];

        IReadOnlyList<EnvioAConferir> todos = await ListarAsync(null, int.MaxValue);
        IReadOnlyList<EnvioAConferir> seguinte = await ListarAsync(naOrdem[0].ConvocacaoId, 1);

        todos.Where(envio => envio.ProcessoSeletivoId == naOrdem[0].ProcessoSeletivoId).Should().Equal(naOrdem);
        seguinte.Should().Equal(naOrdem[1]);
    }

    [Fact(DisplayName = "A leitura de várias convocações traz as bancas só das pedidas")]
    public async Task LerVariasConvocacoes_TrazSoAsPedidas()
    {
        ConvocadosParaAsBancasDeTeste cenario = await ComBancasProntasAsync(nameof(LerVariasConvocacoes_TrazSoAsPedidas));
        List<EnvioAConferir> convocados = await cenario.ConvocarAsync(3);
        Guid rascunho = (await cenario.ConvocarAsync(1, SituacaoDoPreenchimento.Rascunho)).Single().ConvocacaoId;
        await EncaminharJuntasAsync(cenario, [convocados[0], convocados[2]]);
        Guid[] pedidas = [convocados[0].ConvocacaoId, convocados[1].ConvocacaoId, rascunho];
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();

        IReadOnlyDictionary<(Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId), Guid> bancas =
            await Repositorio(escopo).ListarBancasDasConvocacoesAsync(pedidas, CancellationToken.None);

        bancas.Keys.Should().Equal((pedidas[0], cenario.Bancas[0]));
    }

    [Fact(DisplayName = "Só uma réplica por vez confere os pendentes, até o fim da transação dela")]
    public async Task TentarExclusividade_DuasTransacoes_SoUmaConsegue()
    {
        await using AsyncServiceScope primeira = fixture.Factory.Services.CreateAsyncScope();
        await using AsyncServiceScope segunda = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction daPrimeira = await AbrirAsync(primeira);
        await using IDbContextTransaction daSegunda = await AbrirAsync(segunda);

        (await TentarAsync(primeira)).Should().BeTrue();
        (await TentarAsync(segunda)).Should().BeFalse();
        await daPrimeira.CommitAsync();
        (await TentarAsync(segunda)).Should().BeTrue();
    }

    private async Task<ConvocadosParaAsBancasDeTeste> ComBancasProntasAsync(string nome, int quantasBancas = 2)
    {
        ConvocadosParaAsBancasDeTeste cenario = await ConvocadosParaAsBancasDeTeste.CriarAsync(fixture, nome, quantasBancas: quantasBancas);
        foreach (Guid banca in cenario.Bancas) await cenario.DesignarAsync(banca);
        await cenario.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        return cenario;
    }

    private static async Task<Guid[]> EncaminharJuntasAsync(ConvocadosParaAsBancasDeTeste cenario, IReadOnlyList<EnvioAConferir> convocados)
    {
        await Task.WhenAll(convocados.Select(cenario.EncaminharAsync));
        return [.. convocados.Select(static convocado => convocado.ConvocacaoId)];
    }

    /// <summary>Encaminha uma pessoa de cada vez e devolve as bancas, na ordem das pessoas.</summary>
    private static async Task<Guid[]> BancasQueReceberamAsync(ConvocadosParaAsBancasDeTeste cenario, List<EnvioAConferir> convocados)
    {
        List<Guid> bancas = [];
        foreach (EnvioAConferir convocado in convocados)
        {
            await cenario.EncaminharAsync(convocado);
            bancas.Add((await cenario.EncaminhamentosAsync(convocado.ConvocacaoId)).Single().BancaId);
        }

        return [.. bancas];
    }

    private async Task<IReadOnlyList<EnvioAConferir>> ListarAsync(Guid? depoisDe, int limite)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await Repositorio(escopo).ListarEnviosAConferirAsync(depoisDe, limite, CancellationToken.None);
    }

    private static Task<IDbContextTransaction> AbrirAsync(AsyncServiceScope escopo) =>
        escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();

    private static Task<bool> TentarAsync(AsyncServiceScope escopo) => Repositorio(escopo).TentarExclusividadeDaConferenciaAsync(CancellationToken.None);

    private static IEncaminhamentosDaConvocacaoRepository Repositorio(AsyncServiceScope escopo) =>
        escopo.ServiceProvider.GetRequiredService<IEncaminhamentosDaConvocacaoRepository>();
}
