namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Seed;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class FormatoDosFatosSemeadosTests
{
    [Fact(DisplayName = "Todo fato semeado respeita a regra de formato do domínio")]
    public void Criar_FatosSemeados_NaoRecusaFormato()
    {
        foreach (FatoCandidatoSeedItem item in FatoCandidatoSeed.Itens)
        {
            Result<FatoCandidato> resultado = CriacaoDoFato.Criar(
                new DescritivoDoFato(item.Codigo, item.Nome, item.Descricao), item.Origem, item.Binding,
                new DefinicaoDoFato(item.Dominio, item.Cardinalidade, item.FonteValores, item.Formato, item.PontoResolucao,
                    item.Escopo, item.ClassificacaoProtecao, item.FinalidadeTratamento, item.HipoteseLegal), sistema: true);
            resultado.Errors.Select(static erro => erro.Error.Code).Should().NotContain(
                [FatoCandidatoErrorCodes.FormatoInvalido, FatoCandidatoErrorCodes.FormatoObrigatorio, FatoCandidatoErrorCodes.FormatoForaDeTexto],
                $"o formato de {item.Codigo} deve respeitar seu domínio");
        }
    }
}
