namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using static CenarioDoPrazoDaManifestacao;

public sealed class DefinirPrazoDaManifestacaoCommandHandlerTests
{
    [Fact(DisplayName = "O primeiro prazo guarda a versão vigente, a fase, a conta e o instante do pedido")]
    public async Task Definir_PrimeiroPrazo_Grava()
    {
        CenarioDoPrazoDaManifestacao cenario = new();

        (await cenario.DefinirAsync(1, 1, 10)).IsSuccess.Should().BeTrue();

        PrazoDaManifestacaoDeInteresse gravado = cenario.Gravado();
        gravado.ProcessoSeletivoId.Should().Be(cenario.ProcessoId);
        gravado.VersaoConfiguracaoId.Should().Be(await cenario.VersaoVigenteAsync());
        gravado.FaseChave.Should().Be(cenario.FaseComChamadas.Chave);
        (gravado.NumeroDaChamada.Valor, gravado.Inicio, gravado.Fim).Should().Be((1, Agora.AddDays(1), Agora.AddDays(10)));
        (gravado.DefinidoPor, gravado.DefinidoEm).Should().Be((Conta, Agora));
        gravado.SubstituiId.Should().BeNull();
        await cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O processo é bloqueado antes do acesso, do relógio e da leitura da versão")]
    public async Task Definir_BloqueiaAntesDeLer()
    {
        CenarioDoPrazoDaManifestacao cenario = new();

        await cenario.DefinirAsync(1, 1, 10);

        Received.InOrder(() =>
        {
            _ = cenario.Processos.TravarParaLeituraAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = cenario.Verificador.ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
            _ = cenario.Relogio.GetUtcNow();
            _ = cenario.Processos.ObterVersaoVigenteAsync(cenario.ProcessoId, Agora, Arg.Any<CancellationToken>());
        });
    }

    [Theory(DisplayName = "O acesso perdido enquanto o pedido esperava é recusado sem ler a versão nem gravar")]
    [InlineData(ResultadoDoAcesso.Negado, "ProcessoSeletivo.NaoEncontrado")]
    [InlineData(ResultadoDoAcesso.Impedido, ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ProcessoSeletivoErrorCodes.IdentidadeIncompleta)]
    public async Task Definir_AcessoRecusadoDepoisDoBloqueio_Recusa(ResultadoDoAcesso acesso, string codigo)
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.Verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(acesso);

        (await cenario.DefinirAsync(1, 1, 10)).Error!.Code.Should().Be(codigo);

        await cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "O adiamento do prazo aberto grava outro registro, que substitui o atual e conserva a versão dele")]
    public async Task Definir_PrazoAbertoAdiado_Substitui()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        PrazoDaManifestacaoDeInteresse atual = cenario.ComPrazo(1, -5, 5);

        (await cenario.DefinirAsync(1, -5, 8)).IsSuccess.Should().BeTrue();

        PrazoDaManifestacaoDeInteresse gravado = cenario.Gravado();
        gravado.SubstituiId.Should().Be(atual.Id);
        gravado.VersaoConfiguracaoId.Should().Be(atual.VersaoConfiguracaoId);
        (gravado.Inicio, gravado.Fim, gravado.DefinidoPor).Should().Be((atual.Inicio, Agora.AddDays(8), Conta));
    }

    [Fact(DisplayName = "O prazo encerrado no dia anterior reabre em um registro que aponta o anterior")]
    public async Task Definir_PrazoEncerradoAdiado_Substitui()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        PrazoDaManifestacaoDeInteresse anterior = cenario.ComPrazo(1, -5, -1);

        (await cenario.DefinirAsync(1, -5, 2)).IsSuccess.Should().BeTrue();

        PrazoDaManifestacaoDeInteresse gravado = cenario.Gravado();
        gravado.SubstituiId.Should().Be(anterior.Id);
        (gravado.Inicio, gravado.Fim, gravado.VersaoConfiguracaoId)
            .Should().Be((anterior.Inicio, Agora.AddDays(2), anterior.VersaoConfiguracaoId));
    }

    [Fact(DisplayName = "O prazo encerrado recusa mudar o início e antecipar o fim")]
    public async Task Definir_PrazoEncerradoComDatasInvalidas_Recusa()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, -1);

        Result resultado = await cenario.DefinirAsync(1, -4, -2);

        Recusas(resultado).Should().Equal(
            ("inicio", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));
        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "A retificação que retira a declaração não impede alterar o prazo que a chamada já tem")]
    public async Task Definir_DeclaracaoRetirada_AlteraOPrazoExistente()
    {
        CenarioDoPrazoDaManifestacao cenario = new(declaracao: null);
        cenario.ComPrazo(2, -5, 5);

        (await cenario.DefinirAsync(2, -5, 8)).IsSuccess.Should().BeTrue();

        cenario.Gravado().Fim.Should().Be(Agora.AddDays(8));
    }

    [Fact(DisplayName = "Datas iguais às atuais são aceitas sem gravar outro registro")]
    public async Task Definir_DatasIguais_NaoGrava()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);

        (await cenario.DefinirAsync(1, -5, 5)).IsSuccess.Should().BeTrue();

        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "As recusas do primeiro prazo saem todas de uma vez, e nada é gravado")]
    public async Task Definir_PrimeiroPrazoComVariasRecusas_SaemJuntas()
    {
        CenarioDoPrazoDaManifestacao cenario = new(declaracao: null);

        Result resultado = await cenario.DefinirAsync(0, 10, 1, cenario.FaseSemChamadas.Id);

        Recusas(resultado).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            (null, ManifestacaoDeInteresseErrorCodes.NaoPrevista),
            ("numero", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoComFimNaoPosterior));
        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "As recusas da alteração saem todas de uma vez, e nada é gravado")]
    public async Task Definir_AlteracaoComVariasRecusas_SaemJuntas()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        // O prazo de uma fase que uma retificação deixou sem chamadas.
        cenario.ComPrazo(1, -5, 5, cenario.FaseSemChamadas);

        Result resultado = await cenario.DefinirAsync(1, -4, 3, cenario.FaseSemChamadas.Id);

        Recusas(resultado).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("inicio", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));
        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "A outra fase em chamadas não altera o prazo da chamada e responde como a fase não encontrada")]
    public async Task Definir_PrazoDeOutraFase_NaoEncontrada()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);

        Result resultado = await cenario.DefinirAsync(1, -5, 8, cenario.OutraFaseComChamadas.Id);

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await cenario.NadaFoiGravadoAsync();
    }

    [Fact(DisplayName = "A fase que a versão vigente não tem responde como o processo não encontrado")]
    public async Task Definir_FaseForaDaVersao_NaoEncontrada()
    {
        CenarioDoPrazoDaManifestacao cenario = new();

        (await cenario.DefinirAsync(1, 1, 10, Guid.CreateVersion7())).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");

        await cenario.NadaFoiGravadoAsync();
    }

    [Theory(DisplayName = "O pedido que perde para outro simultâneo descarta as alterações e responde o conflito")]
    [InlineData("ux_prazos_manifestacao_interesse_primeiro")]
    [InlineData("ux_prazos_manifestacao_interesse_substitui")]
    public async Task Definir_ConflitoAoSalvar_DescartaERecusa(string indice)
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Violacao(indice));

        (await cenario.DefinirAsync(1, 1, 10)).Error!.Code.Should().Be("uniplus.concorrencia.conflito");

        cenario.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "A falha de gravação que não é conflito de prazo não vira recusa")]
    public async Task Definir_OutraFalhaAoSalvar_Propaga()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.UnitOfWork.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Violacao("outro_indice"));

        await FluentActions.Awaiting(() => cenario.DefinirAsync(1, 1, 10)).Should().ThrowAsync<DbUpdateException>();
    }

    private static DbUpdateException Violacao(string indice) =>
        new("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: indice));

    private static IEnumerable<(string?, string)> Recusas(Result resultado) =>
        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code));
}
