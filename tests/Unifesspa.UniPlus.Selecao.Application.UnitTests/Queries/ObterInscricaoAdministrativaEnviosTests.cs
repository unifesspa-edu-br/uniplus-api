namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.ConsultaAdministrativaDeTeste;

public sealed class ObterInscricaoAdministrativaEnviosTests
{
    [Fact]
    public async Task Consulta_SemDadosPessoais_OmitePropriedadeESemLerEnvios()
    {
        InscricaoAdministrativaDeTeste cenario = DeFernanda();
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        DecisoesDeAcessoDeTeste pessoa = new("operador", PermissaoSelecao.InscricoesConsultar);
        InscricaoAdministrativaDto dto = (await Executar(mundo, pessoa, cenario.ProcessoId, cenario.InscricaoId)).Value!;
        dto.FormulariosEnviados.Should().BeNull();
        JsonSerializer.Serialize(dto).Should().NotContain("FormulariosEnviados");
        await mundo.Envios.DidNotReceiveWithAnyArgs().PorInscricaoAsync(default, default, default);
    }

    [Fact]
    public async Task Consulta_ComDadosPessoais_DevolveEnviosDaInscricao()
    {
        InscricaoAdministrativaDeTeste cenario = DeFernanda();
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        EnvioDeFormulario envio = new("DADOS", "INSCRICAO", Guid.CreateVersion7(), DivulgacaoDeTeste.Relogio.GetUtcNow());
        mundo.Envios.PorInscricaoAsync(cenario.ProcessoId, cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns(new[] { envio });
        DecisoesDeAcessoDeTeste pessoa = new("operador", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        InscricaoAdministrativaDto dto = (await Executar(mundo, pessoa, cenario.ProcessoId, cenario.InscricaoId)).Value!;
        dto.FormulariosEnviados.Should().Equal(envio);
    }

    [Fact]
    public async Task Consulta_InscricaoDeOutroProcesso_NaoLeEnvios()
    {
        InscricaoAdministrativaDeTeste cenario = DeFernanda();
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        DecisoesDeAcessoDeTeste pessoa = new("operador", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        await Executar(mundo, pessoa, Guid.CreateVersion7(), cenario.InscricaoId);
        await mundo.Envios.DidNotReceiveWithAnyArgs().PorInscricaoAsync(default, default, default);
    }
}
