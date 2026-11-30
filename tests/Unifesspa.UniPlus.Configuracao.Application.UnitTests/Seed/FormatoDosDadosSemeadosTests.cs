namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Seed;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class FormatoDosDadosSemeadosTests
{
    [Fact(DisplayName = "Todo dado semeado respeita a regra de formato do domínio")]
    public void Criar_DadosSemeados_NaoRecusaFormato()
    {
        foreach (DadoCandidatoSeedItem item in DadoCandidatoSeed.Itens)
        {
            Result<DadoCandidato> resultado = CriacaoDoDado.Criar(
                new DescritivoDoDado(item.Codigo, item.Nome, item.Descricao), item.Origem, item.Binding,
                new DefinicaoDoDado(item.Dominio, item.Cardinalidade, item.FonteValores, item.Formato, item.PontoResolucao,
                    item.Escopo, item.ClassificacaoProtecao, item.FinalidadeTratamento, item.HipoteseLegal), sistema: true);
            resultado.Errors.Select(static erro => erro.Error.Code).Should().NotContain(
                [DadoCandidatoErrorCodes.FormatoInvalido, DadoCandidatoErrorCodes.FormatoObrigatorio, DadoCandidatoErrorCodes.FormatoForaDeTexto],
                $"o formato de {item.Codigo} deve respeitar seu domínio");
        }
    }
}
