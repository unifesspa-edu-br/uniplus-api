namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PapelDaBancaNaEtapaDeConferenciaTests
{
    private static readonly Guid TipoId = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid EtapaId = new("00000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Declarar_DuasBancasIncompativeis_AcumulaOsCamposNaOrdem()
    {
        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao(PapelDaBanca.AvaliaOMerito))
            .DeclararAsync(Etapa(CaraterEtapa.Conferencia), Entrada(2), CancellationToken.None);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("bancas[0].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia),
            ("bancas[1].tipoBancaId", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia));
    }

    [Theory]
    [InlineData(CaraterEtapa.Conferencia)]
    [InlineData(CaraterEtapa.Classificatoria)]
    public async Task Declarar_TipoQueConfereEApenasPedeReenvio_Aceita(CaraterEtapa carater)
    {
        Result<List<BancaMontada<BancaDaEtapa>>> resultado = await (await Declaracao(PapelDaBanca.ConfereEPedeReenvio))
            .DeclararAsync(Etapa(carater), Entrada(1), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
    }

    private static async Task<DeclaracaoDasBancasDaEtapa> Declaracao(PapelDaBanca papel)
    {
        TipoBancaView tipo = new(TipoId, TipoDeBanca.Entrevista, "Banca de entrevista", null, null, papel, false, false, []);
        return new(new LeituraMemoizada<Guid, TipoBancaView>((_, _) => Task.FromResult<TipoBancaView?>(tipo)),
            await CatalogoDasBancasDeTeste.ModalidadesAsync(), new ChavesDasBancasDoProcesso(),
            CatalogoDasBancasDeTeste.Catalogos(), CatalogoDasBancasDeTeste.Processo());
    }

    private static EtapaProcesso Etapa(CaraterEtapa carater)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.CriarComCaracteristicas(EtapaId, "TIPO", "Tipo",
            new(true, false, false, false, true)).Value!;
        return EtapaProcesso.Criar(ChaveLocal.Criar("etapa").Value!, new("Etapa", carater, tipo, 1, null),
            new(null, null, null, null, null, null, null)).Value!;
    }

    private static EtapaProcessoInput Entrada(int quantidade) => new("Etapa", "CONFERENCIA", EtapaId, 1, CondicaoDoPublico: null, null, null,
        Produtos: [], Bancas: [.. Enumerable.Range(0, quantidade).Select(_ => new BancaDaEtapaInput(TipoId) { ModalidadesDaConvocacao = ["AC"] })], Recursos: []);
}
