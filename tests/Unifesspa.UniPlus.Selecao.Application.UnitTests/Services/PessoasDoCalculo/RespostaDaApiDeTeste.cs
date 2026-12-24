namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization;

/// <summary>Escreve a resposta com as opções de JSON da API, que omitem o campo sem decisão permitida na requisição.</summary>
internal sealed class RespostaDaApiDeTeste
{
    private readonly JsonSerializerOptions _json;

    internal RespostaDaApiDeTeste()
    {
        IHttpContextAccessor acessor = Substitute.For<IHttpContextAccessor>();
        acessor.HttpContext.Returns(new DefaultHttpContext());
        Decisoes = new DecisoesDaRequisicaoHttp(acessor);
        ServiceCollection servicos = new();
        servicos.AddSingleton(acessor);
        servicos.AddAutorizacao(new ConfigurationBuilder().Build());
        using ServiceProvider provedor = servicos.BuildServiceProvider();
        _json = provedor.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
    }

    internal IDecisoesDaRequisicao Decisoes { get; }

    internal JsonElement Escrever<T>(T valor) => JsonSerializer.SerializeToElement(valor, _json);
}
