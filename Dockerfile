# syntax=docker/dockerfile:1

# =============================================================================
# Stage 1 — build (SDK completo, ~800 MB; nada disso vai para a imagem final)
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# 1) Só os arquivos que definem DEPENDÊNCIAS primeiro: props (CPM) + .csproj.
#    Enquanto eles não mudarem, a camada do "dotnet restore" vem do cache do Docker
#    e alterar um .cs não baixa os pacotes NuGet de novo.
#    O .editorconfig vem junto: é ele que transforma o RMG012 do Mapperly em ERRO (peça 5),
#    então o build da imagem quebra pelos mesmos motivos que o build local.
COPY .editorconfig Directory.Build.props Directory.Packages.props ./
COPY src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj src/Lkd.Mapeamento.Api/
RUN dotnet restore src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj

# 2) Agora o código-fonte e o publish (sem restore: já foi feito acima).
#    O mapper é gerado AQUI DENTRO: o source generator do Mapperly roda no compilador durante o publish.
#    Os testes NÃO rodam no build da imagem — veja "Testes" no README.
COPY src/ src/
RUN dotnet publish src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj \
    -c Release \
    -o /app \
    --no-restore \
    /p:UseAppHost=false

# =============================================================================
# Stage 2 — runtime (só o ASP.NET Core runtime)
# =============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080

COPY --from=build /app .

# As imagens oficiais do .NET 8+ já trazem o usuário não-root "app".
USER app

ENTRYPOINT ["dotnet", "Lkd.Mapeamento.Api.dll"]
