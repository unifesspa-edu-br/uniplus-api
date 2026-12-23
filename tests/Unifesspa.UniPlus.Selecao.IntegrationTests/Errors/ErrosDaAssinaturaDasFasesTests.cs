namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;

public sealed class ErrosDaAssinaturaDasFasesTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory]
    [InlineData("Assinantes.Repetido", "repetido", "Pessoa repetida na lista da fase")]
    [InlineData("Assinantes.NaoCadastrado", "nao_cadastrado", "Assinante sem aceite confirmado ou fora do cadastro")]
    [InlineData("Assinantes.Inativo", "inativo", "Pessoa inativa")]
    [InlineData("Assinantes.SemAceiteVigente", "sem_aceite_vigente", "Pessoa sem aceite vigente")]
    [InlineData("Assinantes.SemAutoridadePelaUnidadeDaFase", "sem_autoridade_pela_unidade_da_fase", "Pessoa sem autoridade pela unidade da fase")]
    [InlineData("Assinantes.HierarquiaComCiclo", "hierarquia_com_ciclo", "Hierarquia de unidades com ciclo")]
    public void Recusa_MapeadaPara422ComCodigoETitulo(string dominio, string sufixo, string titulo)
    {
        Mapper.TryGetMapping(dominio, out DomainErrorMapping? mapeamento).Should().BeTrue();

        mapeamento!.Status.Should().Be(StatusCodes.Status422UnprocessableEntity);
        mapeamento.Code.Should().Be("uniplus.selecao.assinantes." + sufixo);
        mapeamento.Title.Should().Be(titulo);
    }

    [Fact]
    public void EmissaoSemAssinantes_NaoMapeada()
    {
        Mapper.TryGetMapping("Assinantes.EmissaoSemAssinantes", out _).Should().BeFalse();
    }
}
