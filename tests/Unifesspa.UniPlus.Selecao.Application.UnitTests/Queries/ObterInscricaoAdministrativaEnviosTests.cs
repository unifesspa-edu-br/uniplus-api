namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.ConsultaAdministrativaDeTeste;

public sealed class ObterInscricaoAdministrativaEnviosTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consulta_ComEnvios_RespeitaPermissaoPessoal(bool permite)
    {
        InscricaoAdministrativaDeTeste cenario = DeFernanda();
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        EnvioDeFormulario envio = new("DADOS", "INSCRICAO", Guid.CreateVersion7(), DateTimeOffset.UnixEpoch);
        (Unifesspa.UniPlus.Selecao.Domain.Entities.Inscricao Inscricao, IReadOnlyList<EnvioDeFormulario> FormulariosEnviados) leitura = (await mundo.Leitura.ObterComEnviosAsync(cenario.InscricaoId, [], CancellationToken.None))!.Value;
        mundo.Leitura.ObterComEnviosAsync(cenario.InscricaoId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns((leitura.Inscricao, (IReadOnlyList<EnvioDeFormulario>)[envio]));
        PermissaoSelecao[] permissoes = permite ? [PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar] : [PermissaoSelecao.InscricoesConsultar];
        InscricaoAdministrativaDto dto = (await Executar(mundo, new("operador", permissoes), cenario.ProcessoId, cenario.InscricaoId)).Value!;
        if (permite) dto.FormulariosEnviados.Should().Equal(envio);
        else JsonSerializer.Serialize(dto, JsonSerializerOptions.Web).Should().NotContain("formulariosEnviados");
    }

    [Fact]
    public async Task Consulta_ComPermissaoESemEnvios_DevolveListaVazia()
    {
        InscricaoAdministrativaDeTeste cenario = DeFernanda();
        InscricaoAdministrativaDeTeste.Mundo mundo = cenario.Montar();
        DecisoesDeAcessoDeTeste pessoa = new("operador", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        InscricaoAdministrativaDto dto = (await Executar(mundo, pessoa, cenario.ProcessoId, cenario.InscricaoId)).Value!;
        dto.FormulariosEnviados.Should().BeEmpty();
        JsonSerializer.Serialize(dto, JsonSerializerOptions.Web).Should().Contain("formulariosEnviados\":[]");
    }
}
